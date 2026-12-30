using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Helio.Controls;
using Helio.Rendering;
using SDL2;
using static SDL2.SDL;

namespace Helio.Core;

/// <summary>
/// Owns SDL and every window. All SDL calls and control tree changes happen on the runtime thread;
/// use <see cref="Invoke"/> from any other thread.
/// </summary>
public sealed class HelioRuntime : IWindowHost, IClipboard
{
    private const int FrameMs = 16;
    // nothing to draw: wait this long for an event; Invoke wakes the loop sooner
    private const int IdleMs = 500;

    private readonly ConcurrentQueue<Action> _queue = new();
    private sealed class OpenWindowEntry(Window window, SdlWindow native)
    {
        public Window Window { get; } = window;
        public SdlWindow Native { get; } = native;
        public RenderAction Draw { get; set; }
        // the size the app gave it, which a dialog keeps when it fits
        public Vector2 DeclaredSize { get; } = window.Size;
        // pixels from the native window's corner
        public Vector2 Offset { get; set; }
    }

    // in opening order: with SingleNativeWindow, the last one is on top and gets the input
    private readonly List<OpenWindowEntry> _windows = [];

    /// <summary>
    /// SDL2 has one native window on Android, so every window is drawn in the first one's: normal windows fill it
    /// and cover the ones below, modal ones keep their size, centered over a dimmed background
    /// </summary>
    internal bool SingleNativeWindow { get; set; } = OperatingSystem.IsAndroid();
    // windows whose SystemPrefersDark is current; cleared when a window gains focus, since the user may have switched themes meanwhile
    private readonly HashSet<Window> _themeChecked = [];
    private Thread? _thread;
    private bool _stopping;
    // Android can still show the first frame after a resize in a buffer of the old size, so another one follows
    private bool _resized;
    // the finger being followed; others are ignored until it lifts
    private long? _finger;

    // SDL2 2.0.18+ sends it; SDL2-CS predates it
    private const SDL_WindowEventID DisplayChanged = (SDL_WindowEventID)18;
    // SDL_RENDER_DEVICE_RESET, missing there too
    private const SDL_EventType DeviceReset = (SDL_EventType)0x2001;

    /// <summary>
    /// Exceptions thrown by event handlers, render actions or invoked work. When nobody subscribes they are rethrown and stop the runtime.
    /// </summary>
    public event Action<Exception>? UnhandledException;

    // Invoke (and so Open) calls SDL_PushEvent before Run: the Linux/macOS sonames must resolve from the start
    public HelioRuntime() => SdlLibraries.Register();

    /// <summary>
    /// Runs the loop on a new thread
    /// </summary>
    public void Start()
    {
        if (_thread is not null)
            throw new InvalidOperationException("Runtime already started");

        _thread = new Thread(Run) { Name = "Helio" };
        _thread.Start();
    }

    /// <summary>
    /// Blocks until the runtime thread exits
    /// </summary>
    public void Join() => _thread?.Join();

    /// <summary>
    /// Queues work for the runtime thread and wakes it. Safe to call before the loop starts.
    /// </summary>
    public void Invoke(Action action)
    {
        _queue.Enqueue(action);

        // SDL_PushEvent is thread-safe; before SDL_Init it just fails and the loop drains the queue on its first turn
        var wake = new SDL_Event { type = SDL_EventType.SDL_USEREVENT };
        SDL_PushEvent(ref wake);
    }

    public void Open(Window window) => Invoke(() => OpenWindow(window));

    /// <summary>
    /// Asks the window to close; its <see cref="Window.Closing"/> handlers can refuse
    /// </summary>
    public void Close(Window window) => Invoke(() => RequestClose(window));

    public void Stop() => Invoke(() => _stopping = true);

    string IClipboard.Text { get => SdlClipboard.Text; set => SdlClipboard.Text = value; }

    int IWindowHost.DisplayCount => SdlWindow.DisplayCount;

    /// <summary>
    /// Runs the loop on the calling thread until the last window closes or <see cref="Stop"/> is called
    /// </summary>
    public void Run()
    {
        SdlLibraries.Register();

        // real pixels on high-DPI Windows screens instead of a blurry bitmap stretch; Window.Scale does the scaling
        SDL_SetHint("SDL_WINDOWS_DPI_AWARENESS", "permonitorv2");
        // fingers arrive as finger events only, which Window turns into taps and pans
        SDL_SetHint("SDL_TOUCH_MOUSE_EVENTS", "0");
        // closing the last window goes through Window.Closing like any other; SDL_QUIT then only means the OS is quitting
        SDL_SetHint("SDL_QUIT_ON_LAST_WINDOW_CLOSE", "0");

        if (SDL_Init(SDL_INIT_VIDEO) < 0)
            throw new InvalidOperationException($"Couldn't initialize SDL: {SDL_GetError()}");

        bool ttfReady = false;

        try
        {
            if (SDL_ttf.TTF_Init() < 0)
                throw new InvalidOperationException($"Couldn't initialize SDL_TTF: {SDL_GetError()}");

            ttfReady = true;
            // on Android it opens the system keyboard, so UpdateSystemKeyboard decides there
            if (!OperatingSystem.IsAndroid())
                SDL_StartTextInput();
            var clock = Stopwatch.StartNew();

            while (!_stopping)
            {
                // waiting instead of polling keeps an idle app off the CPU; frames are drawn only after something happened
                bool busy = _windows.Any(x => x.Window.IsAnimating || x.Window.IsInvalidated);
                bool changed = false;
                if (SDL_WaitEventTimeout(out var evt, busy ? FrameMs : IdleMs) == 1)
                {
                    do Guard(() => HandleEvent(evt));
                    while (SDL_PollEvent(out evt) == 1);
                    changed = true;
                    UpdateCursor();
                }

                while (_queue.TryDequeue(out var action))
                {
                    Guard(action);
                    changed = true;
                }

                if (changed && OperatingSystem.IsAndroid())
                    UpdateSystemKeyboard();

                float elapsed = (float)clock.Elapsed.TotalSeconds;
                clock.Restart();
                foreach (var entry in _windows.ToArray())
                    Guard(() => entry.Window.Update(elapsed));

                // shortcut: any event redraws every window, not only the one it was for; track per window if many windows get slow
                foreach (var group in _windows.GroupBy(x => x.Native).ToArray())
                {
                    if (!changed && !group.Any(x => x.Window.IsAnimating || x.Window.IsInvalidated))
                        continue;

                    foreach (var entry in group)
                        entry.Window.IsInvalidated = false;
                    group.Key.RenderFrame();
                }

                if (_resized)
                    _windows.ForEach(x => x.Window.Invalidate());
                _resized = false;
            }
        }
        finally
        {
            foreach (var entry in _windows.ToArray())
                CloseWindow(entry.Window);

            foreach (var cursor in _cursors.Values)
                SDL_FreeCursor(cursor);
            _cursors.Clear();

            // TTF_Quit would throw again if SDL2_ttf.dll failed to load, hiding the original error
            if (ttfReady)
                SDL_ttf.TTF_Quit();

            SDL_Quit();
        }
    }

    private static readonly Lazy<byte[]> DefaultIcon = new(() =>
    {
        using var stream = typeof(HelioRuntime).Assembly.GetManifestResourceStream("default-appicon.png")!;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    });

    private static byte[]? ReadIcon(string path)
    {
        if (path.Length == 0)
            return null;

        try
        {
            return File.ReadAllBytes(Assets.Resolve(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void OpenWindow(Window window)
    {
        if (_windows.Exists(x => x.Window == window))
            return;

        if (SingleNativeWindow && _windows.Count > 0)
        {
            var below = _windows[^1];
            // one screen, one scale, unless the window sets its own
            window.SystemScale = below.Window.Scale;
            Show(new OpenWindowEntry(window, below.Native));
            return;
        }

        var native = CreateNative(window);
        window.SystemScale = SdlWindow.DisplayScale(native.CurrentDisplay);
        native.Scale = window.Scale;
        if (!SingleNativeWindow)
            native.PixelSize = window.Size * window.Scale;
        native.FullScreen = window.FullScreen;
        native.ActionFailed += Report;

        if (window.Owner is { } owner && _windows.Find(x => x.Window == owner) is { } ownerEntry)
            native.SetOwner(ownerEntry.Native);

        Show(new OpenWindowEntry(window, native));
    }

    private static SdlWindow CreateNative(Window window)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                // zero position means "let SDL center it on the window's display"
                return new SdlWindow(window.Title, window.Size * SdlWindow.DisplayScale(window.Display),
                    window.Position == Vector2.Zero ? null : window.Position,
                    SDL_WindowFlags.SDL_WINDOW_RESIZABLE | (window.Borderless ? SDL_WindowFlags.SDL_WINDOW_BORDERLESS : 0),
                    window.Display);
            }
            // turning the screen or leaving the app while it starts takes Android's surface away for a moment
            catch (InvalidOperationException) when (OperatingSystem.IsAndroid() && attempt < 100)
            {
                // waits here while the app is in the background
                SDL_PumpEvents();
                Thread.Sleep(50);
            }
        }
    }

    private void Show(OpenWindowEntry entry)
    {
        var (window, native) = (entry.Window, entry.Native);
        string? icon = null;
        entry.Draw = new RenderAction((_, _) =>
        {
            // under a window that fills the native one
            if (_windows.IndexOf(entry) < _windows.FindLastIndex(x => x.Native == native && !x.Window.IsModal))
                return;

            // checked lazily, so apps that never use ThemeMode.System never run the detection
            if (window.ThemeMode == ThemeMode.System && _themeChecked.Add(window))
                window.SystemPrefersDark = SystemTheme.PrefersDark();

            if (SingleNativeWindow)
            {
                native.Scale = window.Scale;
                Arrange(entry);
                if (_windows[^1] == entry && _darkBars != window.IsDarkMode)
                {
                    _darkBars = window.IsDarkMode;
                    // restyled now, since the background is painted before the window's own layout
                    window.PerformLayout();
                    DarkBarsChanged?.Invoke(window.IsDarkMode);
                }

                native.Origin = Vector2.Zero;
                bool first = _windows[0] == entry;
                // around the safe area, a dialog dims what is below and other windows extend their background
                native.Context.FillRect(Vector2.Zero, native.PixelSize / window.Scale,
                    window.IsModal && !first ? Color.FromArgb(110, 0, 0, 0) : window.BackgroundColor);
                native.Origin = entry.Offset;

                if (!first)
                {
                    window.Draw(native.Context);
                    return;
                }
            }

            native.Title = window.Title;
            if (icon != window.Icon)
            {
                icon = window.Icon;
                if (!(ReadIcon(icon) is { } image && native.SetIcon(image)))
                    native.SetIcon(DefaultIcon.Value);
            }

            native.DarkTitleBar = window.IsDarkMode;
            native.Display = window.Display;
            native.FullScreen = window.FullScreen;
            native.Borderless = window.Borderless;
            if (native.Scale != window.Scale)
            {
                native.Scale = window.Scale;
                // a fullscreen window keeps its pixels and gets fewer units instead
                if (native.FullScreen)
                    window.Size = native.PixelSize / window.Scale;
                else
                    native.PixelSize = window.Size * window.Scale;
            }

            window.Draw(native.Context);
        }, _nextLayer++);
        native.AddAction(entry.Draw);

        _windows.Add(entry);
        if (SingleNativeWindow)
            Arrange(entry);
        window.Host = this;
        window.Clipboard = this;
        window.TextMeasurer = native.Context;
        window.PerformLayout();
        window.OnCreate();
    }

    // draws windows sharing a native one in opening order
    private ushort _nextLayer = 1;

    // pixels taken by system bars and camera cutouts at the left/top and right/bottom
    private Vector2 _safeStart;
    private Vector2 _safeEnd;
    private bool? _darkBars;

    /// <summary>
    /// Raised with SingleNativeWindow when the top window becomes light or dark, for the system bars' icons
    /// </summary>
    internal event Action<bool>? DarkBarsChanged;

    /// <summary>
    /// Keeps the windows out of the system bars and camera cutouts. In pixels; only for SingleNativeWindow.
    /// </summary>
    internal void SetSafeInsets(int left, int top, int right, int bottom) => Invoke(() =>
    {
        _safeStart = new Vector2(left, top);
        _safeEnd = new Vector2(right, bottom);
        _windows.ForEach(Arrange);
    });

    /// <summary>
    /// The system switched between light and dark
    /// </summary>
    internal void RefreshSystemTheme() => Invoke(_themeChecked.Clear);

    // SingleNativeWindow: the first window and normal ones fill the safe area, dialogs are centered and shrink only to fit
    private void Arrange(OpenWindowEntry entry)
    {
        var window = entry.Window;
        var screen = Vector2.Max(entry.Native.PixelSize - _safeStart - _safeEnd, Vector2.One) / window.Scale;
        window.Size = window.IsModal && _windows[0] != entry ? Vector2.Min(entry.DeclaredSize, screen) : screen;
        var offset = _safeStart + (screen - window.Size) / 2 * window.Scale;
        entry.Offset = new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y));
    }

    /// <summary>
    /// Android's Back: closes the top popup, else asks the top window to close (its <see cref="Window.Closing"/> can refuse)
    /// </summary>
    public void GoBack() => Invoke(() =>
    {
        if (_windows.LastOrDefault()?.Window is not { } window)
            return;

        if (window.HasPopups)
            window.HandleKeyDown(Key.Escape);
        else
            RequestClose(window);
    });

    private void RequestClose(Window window)
    {
        if (_windows.Any(x => x.Window == window) && ConfirmTree(window))
            CloseWindow(window);
    }

    // the window and every window it owns, deepest first, must agree; one refusal keeps them all open
    private bool ConfirmTree(Window window)
    {
        foreach (var owned in _windows.Where(x => x.Window.Owner == window).ToArray())
        {
            if (!ConfirmTree(owned.Window))
                return false;
        }

        return window.ConfirmClosing();
    }

    private void CloseWindow(Window window)
    {
        if (_windows.Find(x => x.Window == window) is not { } entry)
            return;

        // owned windows go first; RequestClose already asked them
        foreach (var owned in _windows.Where(x => x.Window.Owner == window).ToArray())
            CloseWindow(owned.Window);

        _windows.Remove(entry);
        _themeChecked.Remove(window);
        window.OnDestroy();
        // the context's fonts close with the native window
        window.TextMeasurer = null;
        window.Host = null;
        // SDL may be gone by the time the app copies from a closed window
        window.Clipboard = new MemoryClipboard();
        entry.Native.RemoveAction(entry.Draw.Id);
        if (!_windows.Exists(x => x.Native == entry.Native))
            entry.Native.Dispose();
        window.RaiseClosed();

        if (_windows.Count == 0)
            _stopping = true;
    }

    private void HandleEvent(SDL_Event evt)
    {
        // a window with an open modal dialog gets no input; pressing it brings the dialog forward
        if (InputWindow(evt) is { } id && Find(id) is { } target
            && _windows.Find(x => x.Window.Owner == target && x.Window.IsModal)?.Native is { } dialog)
        {
            if (evt.type is SDL_EventType.SDL_MOUSEBUTTONDOWN or SDL_EventType.SDL_FINGERDOWN)
                dialog.Raise();
            return;
        }

        switch (evt.type)
        {
            // the OS is quitting: every window is asked, and the loop ends once they are all closed
            case SDL_EventType.SDL_QUIT:
                foreach (var entry in _windows.ToArray())
                    RequestClose(entry.Window);
                break;

            // Android dropped the graphics context in the background, or the display driver restarted; the event doesn't say which window
            case DeviceReset:
                foreach (var native in _windows.Select(x => x.Native).Distinct())
                    native.ResetRenderer();
                break;

            case SDL_EventType.SDL_WINDOWEVENT when Find(evt.window.windowID) is { } window:
                switch (evt.window.windowEvent)
                {
                    case SDL_WindowEventID.SDL_WINDOWEVENT_CLOSE:
                        RequestClose(window);
                        break;
                    case SDL_WindowEventID.SDL_WINDOWEVENT_SIZE_CHANGED when SingleNativeWindow:
                        _windows.ForEach(Arrange);
                        _resized = true;
                        break;
                    case SDL_WindowEventID.SDL_WINDOWEVENT_SIZE_CHANGED:
                        window.Size = new Vector2(evt.window.data1, evt.window.data2) / window.Scale;
                        break;
                    case DisplayChanged:
                        window.SystemScale = SdlWindow.DisplayScale(evt.window.data1);
                        break;
                    case SDL_WindowEventID.SDL_WINDOWEVENT_MOVED:
                        window.Position = new Vector2(evt.window.data1, evt.window.data2);
                        break;
                    case SDL_WindowEventID.SDL_WINDOWEVENT_FOCUS_GAINED:
                        _themeChecked.Remove(window);
                        break;
                }
                break;

            // touch-synthesized mouse events are skipped: fingers come as finger events
            case SDL_EventType.SDL_MOUSEMOTION when evt.motion.which != SDL_TOUCH_MOUSEID && Find(evt.motion.windowID) is { } window:
                window.HandleMouseMove(ToUnits(window, evt.motion.x, evt.motion.y));
                break;

            case SDL_EventType.SDL_MOUSEBUTTONDOWN when evt.button.which != SDL_TOUCH_MOUSEID && Find(evt.button.windowID) is { } window
                                                         && ToMouseButton(evt.button.button) is { } button:
                window.HandleMouseDown(ToUnits(window, evt.button.x, evt.button.y), button, ToModifiers(SDL_GetModState()));
                break;

            case SDL_EventType.SDL_MOUSEBUTTONUP when evt.button.which != SDL_TOUCH_MOUSEID && Find(evt.button.windowID) is { } window
                                                       && ToMouseButton(evt.button.button) is { } button:
                window.HandleMouseUp(ToUnits(window, evt.button.x, evt.button.y), button);
                break;

            case SDL_EventType.SDL_FINGERDOWN or SDL_EventType.SDL_FINGERMOTION or SDL_EventType.SDL_FINGERUP:
                HandleFinger(evt);
                break;

            case SDL_EventType.SDL_MOUSEWHEEL when Find(evt.wheel.windowID) is { } window:
                window.HandleMouseWheel(new Vector2(evt.wheel.x, evt.wheel.y) * WheelDirection(evt));
                break;

            // before Android 16, SDL takes Back as a key and the activity never hears of it; from 16 on the activity does, besides this key
            case SDL_EventType.SDL_KEYDOWN when OperatingSystem.IsAndroid() && evt.key.keysym.sym == SDL_Keycode.SDLK_AC_BACK:
                if (evt.key.repeat == 0 && !OperatingSystem.IsAndroidVersionAtLeast(36))
                    GoBack();
                break;

            case SDL_EventType.SDL_KEYDOWN when Find(evt.key.windowID) is { } window && ToKey(evt.key.keysym.sym) is not Key.Unknown and var key:
                window.HandleKeyDown(key, ToModifiers(evt.key.keysym.mod));
                break;

            case SDL_EventType.SDL_TEXTINPUT when Find(evt.text.windowID) is { } window:
                unsafe
                {
                    window.HandleTextInput(Marshal.PtrToStringUTF8((nint)evt.text.text) ?? "");
                }
                break;
        }
    }

    // the top one when several share the native window
    private OpenWindowEntry? FindEntry(uint windowId) => _windows.FindLast(x => x.Native.Id == windowId);

    private Window? Find(uint windowId) => FindEntry(windowId)?.Window;

    // from pixels in the native window
    private Vector2 ToUnits(Window window, float x, float y) =>
        (new Vector2(x, y) - _windows.Find(e => e.Window == window)!.Offset) / window.Scale;

    private static uint? InputWindow(SDL_Event evt) => evt.type switch
    {
        SDL_EventType.SDL_MOUSEMOTION => evt.motion.windowID,
        SDL_EventType.SDL_MOUSEBUTTONDOWN or SDL_EventType.SDL_MOUSEBUTTONUP => evt.button.windowID,
        SDL_EventType.SDL_MOUSEWHEEL => evt.wheel.windowID,
        SDL_EventType.SDL_KEYDOWN or SDL_EventType.SDL_KEYUP => evt.key.windowID,
        SDL_EventType.SDL_TEXTINPUT => evt.text.windowID,
        SDL_EventType.SDL_FINGERDOWN or SDL_EventType.SDL_FINGERMOTION or SDL_EventType.SDL_FINGERUP => FingerWindow(evt),
        _ => null
    };

    private readonly Dictionary<CursorShape, nint> _cursors = [];
    // null until the first update: SDL's X11 default cursor inherits the root window's, which rootless XWayland (Cutefish, others) leaves blank,
    // so the arrow must be set explicitly
    private CursorShape? _cursor;

    // the cursor of the window under the mouse
    private void UpdateCursor()
    {
        var focus = SDL_GetMouseFocus();
        if (focus == 0 || Find(SDL_GetWindowID(focus)) is not { } window || window.CurrentCursor is var shape && shape == _cursor)
            return;

        _cursor = shape;
        if (!_cursors.TryGetValue(shape, out var cursor))
        {
            _cursors[shape] = cursor = SDL_CreateSystemCursor(shape switch
            {
                CursorShape.IBeam => SDL_SystemCursor.SDL_SYSTEM_CURSOR_IBEAM,
                CursorShape.Hand => SDL_SystemCursor.SDL_SYSTEM_CURSOR_HAND,
                CursorShape.Wait => SDL_SystemCursor.SDL_SYSTEM_CURSOR_WAIT,
                CursorShape.Crosshair => SDL_SystemCursor.SDL_SYSTEM_CURSOR_CROSSHAIR,
                CursorShape.SizeWE => SDL_SystemCursor.SDL_SYSTEM_CURSOR_SIZEWE,
                CursorShape.SizeNS => SDL_SystemCursor.SDL_SYSTEM_CURSOR_SIZENS,
                CursorShape.SizeAll => SDL_SystemCursor.SDL_SYSTEM_CURSOR_SIZEALL,
                CursorShape.No => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NO,
                _ => SDL_SystemCursor.SDL_SYSTEM_CURSOR_ARROW
            });
        }

        SDL_SetCursor(cursor);
    }

    // the text control the Android system keyboard is open for
    private Control? _typing;

    // Android: the system keyboard follows the focused text control, unless TouchMode shows Helio's own
    private void UpdateSystemKeyboard()
    {
        var top = _windows.LastOrDefault();
        var focused = top?.Window is { TouchMode: false, Focused: { TakesTextInput: true } control } ? control : null;
        if (focused == _typing)
            return;

        _typing = focused;
        if (focused is null)
        {
            SDL_StopTextInput();
            return;
        }

        // Android pans the window so this area stays above the keyboard
        float scale = top!.Window.Scale;
        var position = focused.AbsolutePosition * scale + top.Offset;
        var size = focused.Size * scale;
        var area = new SDL_Rect { x = (int)position.X, y = (int)position.Y, w = (int)size.X, h = (int)size.Y };
        SDL_SetTextInputRect(ref area);
        SDL_StartTextInput();
    }

    // one finger at a time: taps, pans and drags; pinch and other multi-finger gestures are ignored
    private void HandleFinger(SDL_Event evt)
    {
        var finger = evt.tfinger;
        if (FindEntry(FingerWindow(evt)) is not { } entry)
            return;

        if (evt.type == SDL_EventType.SDL_FINGERDOWN)
        {
            if (_finger is not null)
                return;
            _finger = finger.fingerId;
        }
        else if (_finger != finger.fingerId)
        {
            return;
        }

        var (window, native) = (entry.Window, entry.Native);
        // finger coordinates are 0..1 across the native window
        var point = ToUnits(window, finger.x * native.PixelSize.X, finger.y * native.PixelSize.Y);

        switch (evt.type)
        {
            case SDL_EventType.SDL_FINGERDOWN:
                window.HandleTouchDown(point);
                break;
            case SDL_EventType.SDL_FINGERMOTION:
                window.HandleTouchMove(point);
                break;
            default:
                _finger = null;
                window.HandleTouchUp(point);
                // the user may have closed the system keyboard: tapping the text control again reopens it
                if (SDL_IsScreenKeyboardShown(native.Handle) == SDL_bool.SDL_FALSE)
                    _typing = null;
                break;
        }
    }

    // SDL2-CS's SDL_TouchFingerEvent predates windowID at offset 44; older SDL leaves it 0, so fall back to the focused window
    private static unsafe uint FingerWindow(SDL_Event evt)
    {
        uint id = *(uint*)((byte*)&evt + 44);
        return id != 0 ? id : SDL_GetWindowID(SDL_GetKeyboardFocus());
    }

    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Report(ex);
        }
    }

    private void Report(Exception ex)
    {
        if (UnhandledException is null)
            ExceptionDispatchInfo.Throw(ex);

        UnhandledException(ex);
    }

    // SDL2-CS's SDL_MouseWheelEvent predates the direction field at offset 24; 1 = SDL_MOUSEWHEEL_FLIPPED (natural scrolling)
    private static unsafe float WheelDirection(SDL_Event evt) => *(uint*)((byte*)&evt + 24) == 1 ? -1 : 1;

    private static MouseButton? ToMouseButton(byte button) => button switch
    {
        (byte)SDL_BUTTON_LEFT => MouseButton.Left,
        (byte)SDL_BUTTON_MIDDLE => MouseButton.Middle,
        (byte)SDL_BUTTON_RIGHT => MouseButton.Right,
        _ => null
    };

    private static Key ToKey(SDL_Keycode sym) => sym switch
    {
        SDL_Keycode.SDLK_BACKSPACE => Key.Backspace,
        SDL_Keycode.SDLK_DELETE => Key.Delete,
        SDL_Keycode.SDLK_LEFT => Key.Left,
        SDL_Keycode.SDLK_RIGHT => Key.Right,
        SDL_Keycode.SDLK_UP => Key.Up,
        SDL_Keycode.SDLK_DOWN => Key.Down,
        SDL_Keycode.SDLK_HOME => Key.Home,
        SDL_Keycode.SDLK_END => Key.End,
        SDL_Keycode.SDLK_RETURN or SDL_Keycode.SDLK_KP_ENTER => Key.Enter,
        SDL_Keycode.SDLK_TAB => Key.Tab,
        SDL_Keycode.SDLK_ESCAPE => Key.Escape,
        >= SDL_Keycode.SDLK_a and <= SDL_Keycode.SDLK_z => Key.A + (sym - SDL_Keycode.SDLK_a),
        SDL_Keycode.SDLK_SPACE => Key.Space,
        SDL_Keycode.SDLK_PAGEUP => Key.PageUp,
        SDL_Keycode.SDLK_PAGEDOWN => Key.PageDown,
        >= SDL_Keycode.SDLK_F1 and <= SDL_Keycode.SDLK_F12 => Key.F1 + (sym - SDL_Keycode.SDLK_F1),
        _ => Key.Unknown
    };

    private static KeyModifiers ToModifiers(SDL_Keymod mod)
    {
        // Command plays Ctrl's role on macOS (Cmd+C, Cmd+V)
        var control = OperatingSystem.IsMacOS() ? SDL_Keymod.KMOD_GUI : SDL_Keymod.KMOD_CTRL;
        return ((mod & SDL_Keymod.KMOD_SHIFT) != 0 ? KeyModifiers.Shift : 0)
            | ((mod & control) != 0 ? KeyModifiers.Control : 0)
            | ((mod & SDL_Keymod.KMOD_ALT) != 0 ? KeyModifiers.Alt : 0);
    }
}
