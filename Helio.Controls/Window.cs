using System.ComponentModel;
using System.Drawing;
using System.Numerics;
using Helio.Controls.Styling;
using Helio.Rendering;

namespace Helio.Controls;

public enum ThemeMode
{
    Light,
    Dark,

    /// <summary>
    /// Follows the operating system's light/dark setting
    /// </summary>
    System
}

/// <summary>
/// Root of a control tree. The runtime feeds it translated platform input through the Handle* methods.
/// </summary>
public class Window : Panel
{
    public string Title { get; set; } = "Helio";

    /// <summary>
    /// Image file for the title bar and taskbar, absolute or relative to <see cref="Assets.BaseDirectory"/>.
    /// Empty, missing or unreadable files show Helio's default icon.
    /// </summary>
    public string Icon { get; set; } = "";

    /// <summary>
    /// TTF file for this window's text, through <see cref="Assets"/>; empty, or a file that can't be read, uses the default font
    /// </summary>
    public string FontFile { get; set; } = "";

    // a hosted window (the designer canvas) shares its host's measurer, so the host's font comes back afterwards
    private string UseFont(ITextMeasurer text)
    {
        var previous = text.FontFile;
        text.FontFile = FontFile.Length > 0 ? Assets.Resolve(FontFile) : "";
        return previous;
    }

    public ThemeMode ThemeMode { get; set; } = ThemeMode.Light;

    /// <summary>
    /// What shows this window; the runtime sets it while the window is open. Null for a window that isn't open.
    /// </summary>
    public IWindowHost? Host { get; set; }

    /// <summary>
    /// Opens another window through this window's host
    /// </summary>
    /// <exception cref="InvalidOperationException">When this window isn't open</exception>
    public void ShowWindow(Window window) =>
        (Host ?? throw new InvalidOperationException("Only an open window can open other windows")).Open(window);

    /// <summary>
    /// Closes this window, as its close button would (<see cref="Closing"/> can cancel it). Does nothing when it isn't open.
    /// </summary>
    public void Close() => Host?.Close(this);

    /// <summary>
    /// Raised when the window is asked to close: its close button, Alt+F4, the OS quitting or <see cref="Close"/>.
    /// Set <see cref="CancelEventArgs.Cancel"/> to keep it open, e.g. to ask about unsaved changes first.
    /// </summary>
    public event EventHandler<CancelEventArgs>? Closing;

    /// <summary>
    /// Raised after the window closed
    /// </summary>
    public event EventHandler? Closed;

    /// <summary>
    /// Whether the window may close; raises <see cref="Closing"/>. The host calls it.
    /// </summary>
    internal bool ConfirmClosing()
    {
        var args = new CancelEventArgs();
        Closing?.Invoke(this, args);
        return !args.Cancel;
    }

    /// <summary>
    /// Raises <see cref="Closed"/>. The host calls it after the native window is gone.
    /// </summary>
    internal void RaiseClosed() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Window this one belongs to: it stays above its owner (Windows) and closes with it. Set it before opening.
    /// </summary>
    public Window? Owner { get; set; }

    /// <summary>
    /// Opened by <see cref="ShowModal"/>: while it is open its owner gets no input, and clicking the owner brings it forward
    /// </summary>
    public bool IsModal { get; private set; }

    /// <summary>
    /// Opens a dialog window owned by this one and blocks this window's input until it closes; <see cref="Closed"/> tells when
    /// </summary>
    public void ShowModal(Window dialog)
    {
        dialog.Owner = this;
        dialog.IsModal = true;
        ShowWindow(dialog);
    }

    private bool _systemPrefersDark;

    /// <summary>
    /// The operating system's dark setting, kept up to date by the runtime while <see cref="ThemeMode"/> is System.
    /// A window hosted inside another tree, as in a designer, reads it from its host.
    /// </summary>
    public bool SystemPrefersDark
    {
        get => Parent?.Root is Window host ? host.SystemPrefersDark : _systemPrefersDark;
        internal set => _systemPrefersDark = value;
    }

    public bool IsDarkMode => ThemeMode == ThemeMode.Dark || (ThemeMode == ThemeMode.System && SystemPrefersDark);

    /// <summary>
    /// Touch screen use: stylesheets' <c>@media (pointer: coarse)</c> rules apply (the default theme makes targets larger),
    /// and focusing a text box shows the <see cref="OnScreenKeyboard"/>
    /// </summary>
    public bool TouchMode
    {
        get => _touchMode;
        set
        {
            _touchMode = value;
            UpdateKeyboard();
        }
    }

    private bool _touchMode;

    private float? _scale;

    /// <summary>
    /// Pixels per layout unit: sizes, positions and fonts are multiplied by it on screen. Defaults to <see cref="SystemScale"/>.
    /// </summary>
    public float Scale { get => _scale ?? SystemScale; set => _scale = value; }

    /// <summary>
    /// The display's scale (Windows DPI / 96), kept up to date by the runtime
    /// </summary>
    public float SystemScale { get; internal set; } = 1;

    /// <summary>
    /// Fills the screen without borders, for kiosks and customer displays
    /// </summary>
    public bool FullScreen { get; set; }

    /// <summary>
    /// Hides the native title bar and borders, so the user can't move the window; the app must offer its own way to close it
    /// </summary>
    public bool Borderless { get; set; }

    /// <summary>
    /// Monitor the window opens on (0 = primary); an index past the last monitor uses the primary.
    /// Changing it while open moves the window there.
    /// </summary>
    public int Display { get; set; }

    /// <summary>
    /// Applied in order after <see cref="Stylesheet.Default"/> and <see cref="StylesheetFiles"/>, so later sheets win ties
    /// </summary>
    public List<Stylesheet> Stylesheets { get; } = [];

    private string _stylesheetFiles = "";
    private readonly List<Stylesheet> _fileSheets = [];
    private readonly List<string> _stylesheetErrors = [];

    /// <summary>
    /// CSS files loaded when set, separated by ';', absolute or relative to <see cref="Assets.BaseDirectory"/>.
    /// Declaring them in the layout lets the designer and its preview show the app's styles.
    /// A file that can't be read or parsed is skipped and reported in <see cref="StylesheetErrors"/>.
    /// </summary>
    public string StylesheetFiles
    {
        get => _stylesheetFiles;
        set
        {
            _stylesheetFiles = value;
            _fileSheets.Clear();
            _stylesheetErrors.Clear();

            foreach (var file in value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                try
                {
                    _fileSheets.Add(Stylesheet.Parse(File.ReadAllText(Assets.Resolve(file))));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or StylesheetException or ArgumentException)
                {
                    _stylesheetErrors.Add($"{file}: {ex.Message}");
                }
            }
        }
    }

    /// <summary>
    /// Why files in <see cref="StylesheetFiles"/> weren't applied, empty when they all were
    /// </summary>
    public IReadOnlyList<string> StylesheetErrors => _stylesheetErrors;

    private Control? _hovered;
    private Control? _pressed;
    private Control? _focused;
    // wheel events carry no position
    private Vector2 _mouse;

    private readonly PopupLayer _popupLayer = new();
    private readonly List<(Control Popup, Control? Owner, Action? Closed, bool Modal, bool Persistent)> _popups = [];

    public Window()
    {
        _popupLayer.Parent = this;
        Size = new Vector2(800, 600);
    }

    public bool HasPopups => _popups.Count > 0;

    /// <summary>
    /// Shows a control above everything else. A press outside every popup closes them all and is swallowed,
    /// except on <paramref name="owner"/>, which still gets it so it can toggle the popup itself.
    /// </summary>
    /// <param name="position">Window coordinates; the popup is kept inside the window</param>
    /// <param name="closed">Called once when the popup closes for any reason</param>
    /// <param name="modal">Dims and blocks everything below it; a press outside is swallowed instead of closing it</param>
    /// <param name="persistent">Stays open when pressing or scrolling outside it, and those reach the controls below, as for an on-screen keyboard</param>
    public void ShowPopup(Control popup, Vector2 position, Control? owner = null, Action? closed = null, bool modal = false, bool persistent = false)
    {
        if (popup.Parent is not null)
            throw new InvalidOperationException("Control already has a parent");

        popup.Position = position;
        _popups.Add((popup, owner, closed, modal, persistent));
        if (modal)
            _popupLayer.Modal.Add(popup);
        _popupLayer.Add(popup);

        // styled, sized and clamped now, so it is hittable before the next frame
        if (TextMeasurer is not null)
        {
            CreateStyleEngine().Apply(popup);
            var font = UseFont(TextMeasurer);
            _popupLayer.OnLayout(TextMeasurer);
            TextMeasurer.FontFile = font;
        }
    }

    /// <summary>
    /// Closes the popup and every popup opened after it, such as its submenus
    /// </summary>
    public void ClosePopup(Control popup)
    {
        int index = _popups.FindIndex(x => x.Popup == popup);
        if (index < 0)
            return;

        while (_popups.Count > index)
        {
            var (top, _, closed, _, _) = _popups[^1];
            _popups.RemoveAt(_popups.Count - 1);
            _popupLayer.Remove(top);
            _popupLayer.Modal.Remove(top);
            closed?.Invoke();
        }
    }

    public void CloseAllPopups()
    {
        if (_popups.Count > 0)
            ClosePopup(_popups[0].Popup);
    }

    public void ShowContextMenu(IReadOnlyList<MenuItem> items, Vector2 position) =>
        ShowPopup(new MenuPopup(items), position);

    public override Control? HitTest(Vector2 point) => _popupLayer.HitTest(point) ?? base.HitTest(point);

    protected internal override void OnResize(Vector2 oldSize)
    {
        base.OnResize(oldSize);
        _popupLayer.Size = Size;
    }

    /// <summary>
    /// Measures text for layout outside a frame. The runtime sets it while the window is open.
    /// </summary>
    public ITextMeasurer? TextMeasurer { get; set; }

    /// <summary>
    /// Runs the layout pass now instead of waiting for the next frame. Does nothing without a <see cref="TextMeasurer"/>.
    /// </summary>
    public void PerformLayout()
    {
        if (TextMeasurer is not null)
            OnLayout(TextMeasurer);
    }

    private StyleEngine? _styles;
    private (bool Dark, bool Touch, Stylesheet[] Sheets) _stylesFor;

    // kept between layouts, with its match cache, until the sheets, the scheme or the pointer change
    private StyleEngine CreateStyleEngine()
    {
        bool dark = IsDarkMode, touch = TouchMode;
        if (_styles is not null && _stylesFor.Dark == dark && _stylesFor.Touch == touch && _stylesFor.Sheets.SequenceEqual(_fileSheets.Concat(Stylesheets)))
            return _styles;

        _stylesFor = (dark, touch, _fileSheets.Concat(Stylesheets).ToArray());
        return _styles = new StyleEngine(_stylesFor.Sheets.Prepend(Stylesheet.Default), new HashSet<string>
        {
            dark ? "prefers-color-scheme:dark" : "prefers-color-scheme:light",
            touch ? "pointer:coarse" : "pointer:fine"
        });
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        var font = UseFont(text);
        // styles first: they can change font sizes, which layout measures
        var styles = CreateStyleEngine();
        styles.Apply(this);
        foreach (var popup in _popupLayer.Children)
            styles.Apply(popup);

        if (_keyboard?.Parent is not null && _focused is not null)
            PlaceKeyboard(_focused);

        base.OnLayout(text);
        _popupLayer.OnLayout(text);
        text.FontFile = font;
    }

    private const float ToolTipDelay = 0.5f;
    private const float ToolTipPadding = 4;
    private const int ToolTipFontSize = 12;
    private float _hoverTime;
    // the control whose tooltip is showing
    private Control? _toolTipFor;
    // a press or key hides the tooltip until the cursor moves to another control
    private bool _toolTipSuppressed;

    private bool ToolTipPending => _hovered is { ToolTip.Length: > 0 } && _toolTipFor != _hovered && _pressed is null && !_toolTipSuppressed;

    private void HideToolTip()
    {
        _toolTipFor = null;
        _toolTipSuppressed = true;
    }

    private void DrawToolTip(IRenderContext ctx)
    {
        if (_toolTipFor is not { } control || control != _hovered || control.Root != this)
            return;

        var lines = control.ToolTip.Split('\n');
        var sizes = lines.Select(line => ctx.MeasureText(line, ToolTipFontSize)).ToList();
        var size = new Vector2(sizes.Max(x => x.X), sizes.Sum(x => x.Y)) + new Vector2(2 * ToolTipPadding);
        // below and right of the cursor, kept inside the window
        var pos = Vector2.Clamp(_mouse + new Vector2(12, 20), Vector2.Zero, Vector2.Max(Size - size, Vector2.Zero));

        ctx.FillRect(pos, size, Styled("ToolTipColor", System.Drawing.Color.LightYellow));
        ctx.DrawRect(pos, size, Styled("ToolTipBorderColor", System.Drawing.Color.Gray));
        var textColor = Styled("ToolTipTextColor", System.Drawing.Color.Black);
        float y = pos.Y + ToolTipPadding;
        for (int i = 0; i < lines.Length; i++)
        {
            ctx.DrawText(lines[i], new Vector2(pos.X + ToolTipPadding, y), textColor, ToolTipFontSize);
            y += sizes[i].Y;
        }
    }

    /// <summary>
    /// Mouse cursor for the pressed control, else the hovered one: the first <see cref="Control.Cursor"/> or
    /// <see cref="Control.CursorAt"/> up the tree that isn't Default, else the arrow. The runtime shows it.
    /// </summary>
    public CursorShape CurrentCursor
    {
        get
        {
            for (var control = _pressed ?? _hovered; control is not null && control.Root == this; control = control.Parent)
            {
                var shape = control.Cursor != CursorShape.Default ? control.Cursor : control.CursorAt(_mouse);
                if (shape != CursorShape.Default)
                    return shape;
            }

            return CursorShape.Arrow;
        }
    }

    private OnScreenKeyboard? _keyboard;
    // the box whose keyboard was hidden with its hide key or Escape; it stays hidden until focus moves or the box is tapped
    private Control? _keyboardDismissed;
    private bool _closingKeyboard;

    /// <summary>
    /// The keyboard <see cref="TouchMode"/> shows below or above the focused text box, null while hidden
    /// </summary>
    public OnScreenKeyboard? OnScreenKeyboard => _keyboard?.Parent is null ? null : _keyboard;

    private void UpdateKeyboard()
    {
        if (_focused != _keyboardDismissed)
            _keyboardDismissed = null;

        bool show = TouchMode && _focused is TextBox { ReadOnly: false, KeyboardKind: not KeyboardKind.None } && _focused != _keyboardDismissed
                    && !Descendants(this).OfType<OnScreenKeyboard>().Any();
        if (!show)
        {
            if (_keyboard?.Parent is not null)
            {
                _closingKeyboard = true;
                ClosePopup(_keyboard);
                _closingKeyboard = false;
            }

            return;
        }

        _keyboard ??= new OnScreenKeyboard();
        _keyboard.Layout = ((TextBox)_focused!).KeyboardKind;
        if (_keyboard.Parent is null)
            ShowPopup(_keyboard, Vector2.Zero, closed: () => _keyboardDismissed = _closingKeyboard ? _keyboardDismissed : _focused, persistent: true);
        PlaceKeyboard(_focused!);
    }

    /// <summary>
    /// Hides the touch keyboard until focus moves to another text box or the focused one is tapped
    /// </summary>
    public void DismissKeyboard()
    {
        if (_keyboard?.Parent is not null)
            ClosePopup(_keyboard);
    }

    // below the box when it fits, else above it, else at the bottom of the window
    private void PlaceKeyboard(Control box)
    {
        var keyboard = _keyboard!;
        keyboard.Size = keyboard.PreferredSize(Size.X);
        var pos = box.AbsolutePosition;
        float below = pos.Y + box.Size.Y + 4;
        float y = below + keyboard.Size.Y <= Size.Y ? below
            : pos.Y - keyboard.Size.Y - 4 >= 0 ? pos.Y - keyboard.Size.Y - 4
            : Size.Y - keyboard.Size.Y;
        keyboard.Position = new Vector2(Math.Clamp(pos.X, 0, MathF.Max(Size.X - keyboard.Size.X, 0)), MathF.Max(y, 0));
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        OnLayout(ctx);
        var font = UseFont(ctx);
        base.OnDraw(ctx);
        _popupLayer.Draw(ctx);
        DrawErrorHint(ctx);
        DrawToolTip(ctx);
        DrawToast(ctx);
        DrawOverlay?.Invoke(ctx);
        ctx.FontFile = font;
    }

    /// <summary>
    /// Raised at the end of every frame, so tools such as Helio.Diagnostics can draw over everything
    /// </summary>
    public event Action<IRenderContext>? DrawOverlay;

    private string? _toast;
    private float _toastLeft;

    /// <summary>
    /// Shows a short message near the bottom that goes away by itself and takes no input; a new one replaces it. '\n' breaks lines.
    /// </summary>
    // shortcut: the runtime's idle wait can end it half a second early or late, and long lines aren't wrapped
    public void ShowToast(string text, float seconds = 3)
    {
        (_toast, _toastLeft) = (text, seconds);
        Invalidate();
    }

    private void DrawToast(IRenderContext ctx)
    {
        if (_toast is null)
            return;

        const float padding = 12;
        // clear of a bottom tab bar
        const float bottom = 72;
        int fontSize = Styled("ToastFontSize", 14);
        var text = TextBlock.Measure(ctx, _toast, fontSize);
        var size = text + new Vector2(2 * padding);
        var pos = Vector2.Max(new Vector2((Size.X - size.X) / 2, Size.Y - bottom - size.Y), Vector2.Zero);
        ctx.FillRect(pos, size, Styled("ToastColor", System.Drawing.Color.Black));
        TextBlock.Draw(ctx, _toast, pos + new Vector2(padding), text.X, fontSize, Styled("ToastTextColor", System.Drawing.Color.White), TextAlign.Center);
    }

    private const float HintPadding = 4;
    private const int HintFontSize = 12;

    // shortcut: drawn below the focused control without flipping above it at the window's bottom edge; move into ToolTip when that exists
    private void DrawErrorHint(IRenderContext ctx)
    {
        if (_focused is not { ErrorText.Length: > 0 } control || control.Root != this)
            return;

        var size = ctx.MeasureText(control.ErrorText, HintFontSize) + new Vector2(2 * HintPadding, 2 * HintPadding);
        var pos = control.AbsolutePosition + new Vector2(0, control.Size.Y + 2);
        pos.X = Math.Clamp(pos.X, 0, MathF.Max(Size.X - size.X, 0));
        ctx.FillRect(pos, size, Styled("ErrorColor", System.Drawing.Color.Firebrick));
        ctx.DrawText(control.ErrorText, pos + new Vector2(HintPadding, HintPadding), Styled("ErrorTextColor", System.Drawing.Color.White), HintFontSize);
    }

    /// <summary>
    /// Content origin. <see cref="Control.Position"/> is the window position on screen, so it is ignored
    /// even when the window is hosted inside another tree, as in a designer.
    /// </summary>
    public override Vector2 AbsolutePosition => Parent is null ? Vector2.Zero : base.AbsolutePosition - Position;

    /// <summary>
    /// Modifier keys held during the last key or mouse button event, set by <see cref="HandleKeyDown"/> and <see cref="HandleMouseDown"/>.
    /// Controls read it from their root window.
    /// </summary>
    public KeyModifiers Modifiers { get; private set; }

    /// <summary>
    /// Used by text controls for copy and paste. The runtime sets the system clipboard while the window is open.
    /// </summary>
    public IClipboard Clipboard { get; set; } = new MemoryClipboard();

    public Control? Focused => _focused;

    public void Focus(Control? control)
    {
        if (_focused == control)
            return;

        var old = _focused;
        if (old is not null)
            old.IsFocused = false;

        _focused = control;

        if (control is not null)
            control.IsFocused = true;

        old?.OnLostFocus();
        for (var parent = old?.Parent; parent is not null; parent = parent.Parent)
            parent.OnDescendantLostFocus();
        control?.OnGotFocus();
        UpdateKeyboard();
    }

    public void HandleMouseMove(Vector2 point)
    {
        DropDetached();
        _mouse = point;

        var hit = HitTest(point);
        if (IsBlocked(hit))
            hit = null;

        SetHovered(hit);

        // a pressed control keeps receiving moves while dragging
        (_pressed ?? hit)?.OnMouseMove(point);
    }

    private void SetHovered(Control? hit)
    {
        if (hit == _hovered)
            return;

        _hoverTime = 0;
        _toolTipFor = null;
        _toolTipSuppressed = false;

        if (_hovered is not null)
            _hovered.IsHovered = false;

        _hovered = hit;

        if (hit is not null)
            hit.IsHovered = true;
    }

    public void HandleMouseDown(Vector2 point, MouseButton button, KeyModifiers modifiers = KeyModifiers.None)
    {
        DropDetached();
        Modifiers = modifiers;
        _mouse = point;
        HideToolTip();

        var hit = HitTest(point);

        // a press outside the popups above the topmost modal closes them and is swallowed
        int modal = TopModal();
        int transient = FirstTransient(modal);
        if (transient >= 0 && PopupIndex(hit) <= modal && !IsPopupOwner(hit))
        {
            ClosePopup(_popups[transient].Popup);
            return;
        }

        if (IsBlocked(hit))
            return;

        if (hit is null || hit.FocusOnClick)
            Focus(hit);

        // tapping the focused box again brings back a keyboard that was hidden
        if (hit is not null && hit == _keyboardDismissed)
        {
            _keyboardDismissed = null;
            UpdateKeyboard();
        }

        if (hit is null)
            return;

        _pressed = hit;
        hit.IsPressed = true;
        hit.OnMouseDown(point, button);
    }

    public void HandleMouseUp(Vector2 point, MouseButton button)
    {
        DropDetached();
        _mouse = point;

        var pressed = _pressed;
        if (pressed is null)
            return;

        _pressed = null;
        pressed.IsPressed = false;
        pressed.OnMouseUp(point, button);

        if (button == MouseButton.Left && HitTest(point) == pressed)
            pressed.OnClick();
    }

    /// <summary>
    /// Sends the wheel to the control under the cursor, bubbling up until one handles it
    /// </summary>
    public void HandleMouseWheel(Vector2 delta)
    {
        DropDetached();

        // popups don't follow scrolled content, so scrolling elsewhere closes them
        var hit = HitTest(_mouse);
        int modal = TopModal();
        int transient = FirstTransient(modal);
        if (transient >= 0 && PopupIndex(hit) <= modal)
            ClosePopup(_popups[transient].Popup);

        if (IsBlocked(hit))
            return;

        for (Control? control = hit; control is not null; control = control.Parent)
        {
            if (control.OnMouseWheel(delta))
                return;
        }
    }

    /// <summary>
    /// Raised for every key before menus, focus navigation and the focused control see it, unless a modal popup is open.
    /// Set <see cref="KeyEventArgs.Handled"/> to stop it there, e.g. for F-key commands.
    /// </summary>
    public event EventHandler<KeyEventArgs>? PreviewKeyDown;

    /// <summary>
    /// Escape closes the topmost popup, an open menu takes every key, then <see cref="PreviewKeyDown"/>, Tab focus navigation,
    /// menu shortcuts and access keys (Alt+letter), Enter/Escape for the default/cancel buttons, and finally the focused control
    /// </summary>
    public void HandleKeyDown(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        DropDetached();
        Modifiers = modifiers;
        HideToolTip();

        if (key == Key.Escape && _popups.Count > 0)
        {
            ClosePopup(_popups[^1].Popup);
            return;
        }

        if (_popups.Count > 0 && _popups[^1].Popup is MenuPopup menu)
        {
            menu.OnKeyDown(key);
            return;
        }

        // below a modal popup only Tab and the focused control (inside the modal) get keys
        bool modal = TopModal() >= 0;
        if (!modal && PreviewKeyDown is { } preview)
        {
            var args = new KeyEventArgs(key, modifiers);
            preview(this, args);
            if (args.Handled)
                return;
        }

        for (var parent = _focused?.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent.OnDescendantKeyDown(key))
                return;
        }

        if (key == Key.Tab && (modifiers & ~KeyModifiers.Shift) == 0)
        {
            MoveFocus(!modifiers.HasFlag(KeyModifiers.Shift));
            return;
        }

        if (!modal && HandleMenuKey(key, modifiers))
            return;

        if (FirstTransient(-1) < 0 && modifiers == KeyModifiers.None && DialogButton(key) is { } button)
        {
            // focus passes through the button so the field being edited commits (OnLostFocus) before the click reads it
            var previous = _focused;
            Focus(button);
            button.OnClick();
            if (_focused == button && previous?.Root == this)
                Focus(previous);
            return;
        }

        _focused?.OnKeyDown(key);
    }

    private bool HandleMenuKey(Key key, KeyModifiers modifiers)
    {
        var bars = Descendants(this).OfType<MenuBar>().ToList();
        var gesture = new KeyGesture(key, modifiers);

        // Delete, letters or Shift+arrows belong to the text being typed; F-keys and Ctrl/Alt gestures still work there
        bool typing = _focused is { TakesTextInput: true } && (modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0 && key is not (>= Key.F1 and <= Key.F12);
        foreach (var bar in typing ? [] : bars)
        {
            if (MenuItem.FindShortcut(bar.Items, gesture) is { } item)
            {
                CloseAllPopups();
                item.PerformClick();
                return true;
            }
        }

        // only Alt: AltGr arrives as Ctrl+Alt and types characters
        return modifiers == KeyModifiers.Alt && bars.Exists(x => x.TryAccessKey(key));
    }

    // Enter clicks the default button unless the focused control takes Enter; Escape clicks the cancel button
    private Button? DialogButton(Key key) => key switch
    {
        Key.Enter when _focused is not { AcceptsEnter: true } => Descendants(this).OfType<Button>().FirstOrDefault(x => x.IsDefault),
        Key.Escape => Descendants(this).OfType<Button>().FirstOrDefault(x => x.IsCancel),
        _ => null
    };

    /// <summary>
    /// Moves focus to the next or previous <see cref="Control.TabStop"/> in tab order, wrapping around, inside the topmost
    /// modal popup if there is one. Radio button groups are one stop, at their checked button. A text box gets its text selected.
    /// </summary>
    public void MoveFocus(bool forward)
    {
        int modal = TopModal();
        // a dropdown left open would no longer follow the focus
        if (FirstTransient(modal) is >= 0 and var transient)
            ClosePopup(_popups[transient].Popup);

        var order = Descendants(modal >= 0 ? _popups[modal].Popup : this).ToList();
        if (order.Count == 0)
            return;

        int start = _focused is null ? -1 : order.IndexOf(_focused);
        if (start < 0)
            start = forward ? -1 : order.Count;

        for (int n = 1; n <= order.Count; n++)
        {
            int index = ((start + (forward ? n : -n)) % order.Count + order.Count) % order.Count;
            if (!IsTabStop(order[index]))
                continue;

            Focus(order[index]);
            if (order[index] is TextBox box)
                box.SelectAll();
            return;
        }
    }

    private static bool IsTabStop(Control control) => control.TabStop && control switch
    {
        RadioButton radio => radio.Group() is var group && (group.Find(x => x.Checked) ?? group[0]) == radio,
        _ => true
    };

    /// <summary>
    /// Visible, enabled controls under the root in tab order: depth first, siblings by TabIndex.
    /// Windows hosted inside the tree (a designer canvas) are separate and skipped.
    /// </summary>
    // shortcut: focus doesn't scroll a ScrollPanel to the focused control, add that when long forms need it
    private static IEnumerable<Control> Descendants(Control root)
    {
        if (root is not Panel panel || root is Expander { Expanded: false })
            yield break;

        foreach (var child in panel.Children.OrderBy(x => x.TabIndex))
        {
            if (!child.IsVisible || !child.Enabled || child is Window)
                continue;

            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    private enum TouchState
    {
        None,
        // down on something scrollable: a tap or a pan, decided by how far the finger moves
        Pending,
        Panning,
        // down on something that isn't scrollable: the finger acts as the left mouse button
        Mouse
    }

    private const float TouchSlop = 10;
    // fling speed lost per second, exponentially
    private const float Friction = 5;
    private const float MinFlingSpeed = 50;

    private TouchState _touch;
    private Vector2 _touchStart;
    private Vector2 _touchLast;
    private Vector2 _panSinceUpdate;
    private Vector2 _panVelocity;
    private Vector2 _fling;
    private Control? _panTarget;

    /// <summary>
    /// A finger touched the window. Over scrollable controls (<see cref="Control.PansOnTouch"/>) a tap clicks on release and
    /// a drag scrolls, flinging on after release (<see cref="Update"/>); elsewhere the finger acts as the left mouse button.
    /// </summary>
    public void HandleTouchDown(Vector2 point)
    {
        DropDetached();
        _fling = Vector2.Zero;
        _touchStart = _touchLast = point;
        _panSinceUpdate = _panVelocity = Vector2.Zero;

        var hit = HitTest(point);
        _panTarget = IsBlocked(hit) ? null : hit;
        if (StartsPan(_panTarget))
        {
            _touch = TouchState.Pending;
            return;
        }

        _touch = TouchState.Mouse;
        HandleMouseMove(point);
        HandleMouseDown(point, MouseButton.Left);
    }

    public void HandleTouchMove(Vector2 point)
    {
        switch (_touch)
        {
            case TouchState.Mouse:
                HandleMouseMove(point);
                break;
            case TouchState.Pending when Vector2.Distance(point, _touchStart) > TouchSlop:
                _touch = TouchState.Panning;
                Pan(point - _touchLast);
                break;
            case TouchState.Panning:
                Pan(point - _touchLast);
                break;
        }

        _touchLast = point;
    }

    public void HandleTouchUp(Vector2 point)
    {
        var state = _touch;
        _touch = TouchState.None;

        switch (state)
        {
            case TouchState.Mouse:
                HandleMouseMove(point);
                HandleMouseUp(point, MouseButton.Left);
                break;
            case TouchState.Pending:
                HandleMouseMove(_touchStart);
                HandleMouseDown(_touchStart, MouseButton.Left);
                HandleMouseUp(_touchStart, MouseButton.Left);
                break;
            case TouchState.Panning when _panVelocity.Length() > MinFlingSpeed:
                _fling = _panVelocity;
                break;
        }

        // a lifted finger is over nothing
        SetHovered(null);
    }

    /// <summary>
    /// Advances animations by the elapsed time: the touch scroll speed and the fling after a pan. The runtime calls it every frame.
    /// </summary>
    public void Update(float seconds)
    {
        if (seconds <= 0)
            return;

        if (_touch == TouchState.Panning)
        {
            // smoothed, so one jittery event doesn't decide the fling
            _panVelocity = Vector2.Lerp(_panVelocity, _panSinceUpdate / seconds, 0.5f);
            _panSinceUpdate = Vector2.Zero;
        }

        if (ToolTipPending && (_hoverTime += seconds) >= ToolTipDelay)
        {
            _toolTipFor = _hovered;
            Invalidate();
        }

        if (_toast is not null && (_toastLeft -= seconds) <= 0)
        {
            _toast = null;
            Invalidate();
        }

        if (_fling == Vector2.Zero)
            return;

        _fling *= MathF.Exp(-Friction * seconds);
        if (_fling.Length() < MinFlingSpeed || !ScrollBy(_fling * seconds))
            _fling = Vector2.Zero;
    }

    /// <summary>
    /// Whether a fling is still scrolling or a tooltip is waiting to show, so the runtime keeps ticking <see cref="Update"/>
    /// </summary>
    public bool IsAnimating => _fling != Vector2.Zero || ToolTipPending;

    /// <summary>
    /// Set by <see cref="Invalidate"/>; the runtime draws the window and clears it
    /// </summary>
    public bool IsInvalidated { get; internal set; }

    /// <summary>
    /// Asks for a new frame. The runtime already draws after input, <see cref="IWindowHost"/> invokes and animations,
    /// so this is only needed for changes made by something else, such as a value read from a device on the runtime thread.
    /// </summary>
    public void Invalidate() => IsInvalidated = true;

    private void Pan(Vector2 delta)
    {
        _panSinceUpdate += delta;
        ScrollBy(delta);
    }

    // content follows the finger: the wheel in fractions of a notch, bubbling up like the wheel
    private bool ScrollBy(Vector2 delta)
    {
        var notches = new Vector2(-delta.X, delta.Y) / ScrollState.WheelStep;
        for (var control = _panTarget; control is not null && control.Root == this; control = control.Parent)
        {
            if (control.OnMouseWheel(notches))
                return true;
        }

        return false;
    }

    private static bool StartsPan(Control? control)
    {
        for (; control is not null; control = control.Parent)
        {
            if (control.PansOnTouch is { } pans)
                return pans;
        }

        return false;
    }

    public void HandleTextInput(string text)
    {
        DropDetached();
        _focused?.OnTextInput(text);
    }

    private int TopModal() => _popups.FindLastIndex(x => x.Modal);

    // first popup above the index that closes on outside presses, -1 when there is none
    private int FirstTransient(int after)
    {
        for (int i = after + 1; i < _popups.Count; i++)
        {
            if (!_popups[i].Persistent)
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Index of the popup the control is in, -1 for the main tree
    /// </summary>
    private int PopupIndex(Control? control)
    {
        for (; control is not null; control = control.Parent)
        {
            if (control.Parent == _popupLayer)
                return _popups.FindIndex(x => x.Popup == control);
        }

        return -1;
    }

    // below the topmost modal popup nothing gets input
    private bool IsBlocked(Control? control) => PopupIndex(control) < TopModal();

    private bool IsPopupOwner(Control? control)
    {
        for (; control is not null; control = control.Parent)
        {
            if (_popups.Exists(x => x.Owner == control))
                return true;
        }

        return false;
    }

    // controls removed from the tree since the last event must stop receiving input
    private void DropDetached()
    {
        if (_hovered is not null && _hovered.Root != this)
        {
            _hovered.IsHovered = false;
            _hovered = null;
        }

        if (_pressed is not null && _pressed.Root != this)
        {
            _pressed.IsPressed = false;
            _pressed = null;
        }

        if (_focused is not null && _focused.Root != this)
            Focus(null);
    }
}
