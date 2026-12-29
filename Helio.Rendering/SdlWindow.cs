using System.Numerics;
using System.Runtime.InteropServices;
using static SDL2.SDL;

namespace Helio.Rendering;

/// <summary>
/// Native window and renderer. Not thread-safe: create, use and dispose it on the thread that initialized SDL.
/// </summary>
public sealed class SdlWindow : IDisposable
{
    public uint Id { get; }
    public nint Handle { get; }
    public nint Renderer { get; private set; }
    public IRenderContext Context => _context;

    /// <summary>
    /// Raised when a <see cref="RenderAction"/> throws
    /// </summary>
    public event Action<Exception>? ActionFailed;

    private readonly SdlRenderContext _context;
    private readonly List<RenderAction> _actions = [];
    private bool _disposed;

    /// <param name="size">In pixels</param>
    /// <param name="position">Screen position, centered on <paramref name="display"/> when null</param>
    public SdlWindow(
        string title,
        Vector2 size,
        Vector2? position = null,
        SDL_WindowFlags flags = SDL_WindowFlags.SDL_WINDOW_RESIZABLE,
        int display = 0)
    {
        _display = ClampDisplay(display);
        int x = position is { } p ? (int)p.X : SDL_WINDOWPOS_CENTERED_DISPLAY(_display);
        int y = position is { } q ? (int)q.Y : SDL_WINDOWPOS_CENTERED_DISPLAY(_display);

        Handle = SDL_CreateWindow(title, x, y, (int)size.X, (int)size.Y, flags);
        if (Handle == 0)
            throw new InvalidOperationException($"Couldn't create SDL window: {SDL_GetError()}");

        Renderer = SDL_CreateRenderer(Handle, -1, SDL_RendererFlags.SDL_RENDERER_ACCELERATED);
        if (Renderer == 0)
        {
            SDL_DestroyWindow(Handle);
            throw new InvalidOperationException($"Couldn't create SDL renderer: {SDL_GetError()}");
        }

        Id = SDL_GetWindowID(Handle);
        _context = new SdlRenderContext(Renderer);
        _title = title;
        _borderless = flags.HasFlag(SDL_WindowFlags.SDL_WINDOW_BORDERLESS);
    }

    /// <summary>
    /// Replaces the renderer after the system lost its graphics device and every texture with it (SDL_RENDER_DEVICE_RESET)
    /// </summary>
    public void ResetRenderer()
    {
        _context.ReleaseTextures();
        SDL_DestroyRenderer(Renderer);
        Renderer = SDL_CreateRenderer(Handle, -1, SDL_RendererFlags.SDL_RENDERER_ACCELERATED);
        if (Renderer == 0)
            throw new InvalidOperationException($"Couldn't create SDL renderer: {SDL_GetError()}");

        _context.SetRenderer(Renderer);
    }

    private string _title;
    private bool? _darkTitleBar;
    private bool _fullScreen;
    private bool _borderless;
    private int _display;

    public static int DisplayCount => Math.Max(SDL_GetNumVideoDisplays(), 1);

    private static int ClampDisplay(int display) => display >= 0 && display < DisplayCount ? display : 0;

    /// <summary>
    /// Pixels per unit of a display: its DPI / 96 on Windows, its density (DPI / 160) on Android, 1 elsewhere
    /// </summary>
    // shortcut: macOS and Linux report physical DPI here, not the desktop scale; use SDL_GetWindowSizeInPixels with SDL3 or per-OS settings there
    public static float DisplayScale(int display) =>
        OperatingSystem.IsWindows() && SDL_GetDisplayDPI(ClampDisplay(display), out _, out float dpi, out _) == 0 && dpi > 0 ? dpi / 96f :
        OperatingSystem.IsAndroid() && SDL_GetDisplayDPI(ClampDisplay(display), out float density, out _, out _) == 0 && density > 0 ? density / 160f : 1;

    // SDL2-CS doesn't bind it
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int SDL_GetDisplayDPI(int displayIndex, out float ddpi, out float hdpi, out float vdpi);

    /// <summary>
    /// Monitor the window is on
    /// </summary>
    public int CurrentDisplay => Math.Max(SDL_GetWindowDisplayIndex(Handle), 0);

    /// <summary>
    /// Monitor to show the window on; setting a different one moves the window there, centered
    /// </summary>
    public int Display
    {
        get => _display;
        set
        {
            value = ClampDisplay(value);
            if (_display == value)
                return;

            _display = value;
            bool fullScreen = _fullScreen;
            // fullscreen windows stay on their monitor, so leave it, move, and come back
            FullScreen = false;
            SDL_SetWindowPosition(Handle, SDL_WINDOWPOS_CENTERED_DISPLAY(value), SDL_WINDOWPOS_CENTERED_DISPLAY(value));
            FullScreen = fullScreen;
        }
    }

    /// <summary>
    /// Borderless fullscreen on the window's monitor
    /// </summary>
    public bool FullScreen
    {
        get => _fullScreen;
        set
        {
            if (_fullScreen == value)
                return;

            _fullScreen = value;
            SDL_SetWindowFullscreen(Handle, value ? (uint)SDL_WindowFlags.SDL_WINDOW_FULLSCREEN_DESKTOP : 0);
        }
    }

    /// <summary>
    /// No title bar or borders. Ignored while <see cref="FullScreen"/> (SDL would drop it): set it again after leaving.
    /// </summary>
    public bool Borderless
    {
        get => _borderless;
        set
        {
            if (_borderless == value || _fullScreen)
                return;

            _borderless = value;
            SDL_SetWindowBordered(Handle, value ? SDL_bool.SDL_FALSE : SDL_bool.SDL_TRUE);
        }
    }

    /// <summary>
    /// Size of the drawable area in pixels
    /// </summary>
    public Vector2 PixelSize
    {
        get
        {
            SDL_GetWindowSize(Handle, out int w, out int h);
            return new Vector2(w, h);
        }
        set => SDL_SetWindowSize(Handle, (int)MathF.Round(value.X), (int)MathF.Round(value.Y));
    }

    /// <summary>
    /// Where the context's origin is, in pixels from the window's corner
    /// </summary>
    public Vector2 Origin
    {
        get => _context.Origin;
        set => _context.Origin = value;
    }

    /// <summary>
    /// Pixels per unit the context draws with
    /// </summary>
    public float Scale
    {
        get => _context.Scale;
        set => _context.Scale = value;
    }

    /// <summary>
    /// Dark native title bar. Only Windows 10 20H1+ applies it; elsewhere it does nothing.
    /// </summary>
    public bool DarkTitleBar
    {
        get => _darkTitleBar ?? false;
        set
        {
            if (_darkTitleBar == value)
                return;

            _darkTitleBar = value;
            if (Hwnd(Handle) is { } hwnd)
            {
                int enabled = value ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref enabled, sizeof(int));
            }
        }
    }

    // the Win32 handle, null elsewhere
    private static nint? Hwnd(nint window)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        var info = new SDL_SysWMinfo();
        SDL_VERSION(out info.version);
        return SDL_GetWindowWMInfo(window, ref info) == SDL_bool.SDL_TRUE ? info.info.win.window : null;
    }

    /// <summary>
    /// Keeps this window above the owner and minimizes it with the owner
    /// </summary>
    // shortcut: Windows only (GWLP_HWNDPARENT); SDL_SetWindowModalFor would cover X11 when Linux matters
    public void SetOwner(SdlWindow owner)
    {
        if (Hwnd(Handle) is { } hwnd && Hwnd(owner.Handle) is { } ownerHwnd)
            SetWindowLongPtr(hwnd, GwlpHwndParent, ownerHwnd);
    }

    private const int GwlpHwndParent = -8;

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);

    public void Raise() => SDL_RaiseWindow(Handle);

    private const int DwmUseImmersiveDarkMode = 20;

    // failure (older Windows) just leaves the default title bar
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    /// <summary>
    /// Caption of the native window; setting it calls SDL only when the text changes
    /// </summary>
    public string Title
    {
        get => _title;
        set
        {
            if (_title == value)
                return;

            _title = value;
            SDL_SetWindowTitle(Handle, value);
        }
    }

    /// <summary>
    /// Sets the title bar and taskbar icon from the bytes of an image file in any SDL2_image format; false when they don't decode
    /// </summary>
    public bool SetIcon(byte[] image)
    {
        // the RWops keeps pointing at the array until IMG_Load_RW frees it, so it stays pinned past the binding's own call
        var pin = GCHandle.Alloc(image, GCHandleType.Pinned);
        try
        {
            var surface = SDL2.SDL_image.IMG_Load_RW(SDL_RWFromMem(image, image.Length), 1);
            if (surface == 0)
                return false;

            SDL_SetWindowIcon(Handle, surface);
            SDL_FreeSurface(surface);
            return true;
        }
        catch (DllNotFoundException)
        {
            // without SDL2_image the window keeps the OS default icon
            return false;
        }
        finally
        {
            pin.Free();
        }
    }

    public void AddAction(RenderAction action)
    {
        _actions.Add(action);
        _actions.Sort((a, b) => a.Priority.CompareTo(b.Priority));
    }

    public void RemoveAction(string id) => _actions.RemoveAll(x => x.Id == id);

    /// <summary>
    /// Clears, runs every action by priority and presents
    /// </summary>
    public void RenderFrame()
    {
        SDL_SetRenderDrawColor(Renderer, 0, 0, 0, 255);
        SDL_RenderClear(Renderer);

        // actions may add or remove actions while running
        foreach (var action in _actions.ToArray())
        {
            var result = action.TryInvoke(Handle, Renderer);

            if (action.ExecuteOnce)
                RemoveAction(action.Id);

            if (!result.Success)
                ActionFailed?.Invoke(result.Exception!);
        }

        SDL_RenderPresent(Renderer);
        _context.EndFrame();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _context.Dispose();
        SDL_DestroyRenderer(Renderer);
        SDL_DestroyWindow(Handle);
    }
}
