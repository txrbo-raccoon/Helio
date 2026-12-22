using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public abstract class Control
{
    private Vector2 _size;

    // unclamped size anchoring works on, so shrinking past zero and growing back restores the original
    private Vector2 _anchoredSize;

    public Vector2 Size
    {
        get => _size;
        set
        {
            _anchoredSize = value;
            SetSize(value);
        }
    }

    /// <summary>
    /// Position relative to the parent
    /// </summary>
    public Vector2 Position { get; set; }

    private Anchor _anchor = Anchor.Top | Anchor.Left;

    /// <summary>
    /// Setting it undocks the control: Anchor and <see cref="Dock"/> exclude each other and the last one set wins
    /// </summary>
    public Anchor Anchor
    {
        get => _anchor;
        set
        {
            _anchor = value;
            Dock = DockStyle.None;
        }
    }

    private DockStyle _dock;
    // bounds before docking, restored when the control is undocked
    private (Vector2 Position, Vector2 Size)? _undockedBounds;

    /// <summary>
    /// The parent sizes and places a docked control; docking resets <see cref="Anchor"/> to Top, Left.
    /// Undocking restores the bounds the control had before.
    /// </summary>
    public DockStyle Dock
    {
        get => _dock;
        set
        {
            if (_dock == value)
                return;

            if (_dock == DockStyle.None)
                _undockedBounds = (Position, Size);

            _dock = value;

            if (value != DockStyle.None)
            {
                _anchor = Anchor.Top | Anchor.Left;
            }
            else if (_undockedBounds is { } bounds)
            {
                Position = bounds.Position;
                Size = bounds.Size;
                _undockedBounds = null;
            }
        }
    }

    public Panel? Parent { get; internal set; }

    /// <summary>
    /// Top of the tree this control belongs to, usually a <see cref="Window"/>
    /// </summary>
    public Control Root => Parent?.Root ?? this;

    /// <summary>
    /// Position in window pixels
    /// </summary>
    public virtual Vector2 AbsolutePosition => (Parent is { } parent ? parent.AbsolutePosition + parent.ContentOffset : Vector2.Zero) + Position;

    private bool _isEnabled = true;

    public bool Enabled
    {
        get => _isEnabled;
        set
        {
            bool wasEnabled = _isEnabled;
            _isEnabled = value;

            if (_isEnabled && !wasEnabled)
                OnEnable();
            else if (!_isEnabled && wasEnabled)
                OnDisable();
        }
    }

    public bool IsVisible { get; set; } = true;

    /// <summary>
    /// The item a <see cref="LayoutPanel.ItemTemplate"/> made this control for; event handlers read it from the sender
    /// </summary>
    public object? DataItem { get; set; }

    /// <summary>
    /// Space kept around the control by docking and layout panels; anchored (absolute) placement ignores it
    /// </summary>
    // shortcut: one value for the four sides, like LayoutPanel.Padding; add per-side values when layouts need them
    public float Margin { get; set; }

    private bool? _tabStop;

    /// <summary>
    /// Whether Tab moves focus here. Defaults to true for controls that take keyboard input.
    /// </summary>
    public bool TabStop { get => _tabStop ?? IsTabStopByDefault; set => _tabStop = value; }

    protected virtual bool IsTabStopByDefault => false;

    /// <summary>
    /// Tab order among siblings, lowest first; equal indexes keep child order
    /// </summary>
    public int TabIndex { get; set; }

    /// <summary>
    /// Validation message set by the app; non-empty marks the control <c>:invalid</c> and the window shows it below the control while focused
    /// </summary>
    public string ErrorText { get; set; } = "";

    /// <summary>
    /// Whether the control's own input is invalid, such as an incomplete mask; also matches <c>:invalid</c>
    /// </summary>
    public virtual bool HasInputError => false;

    /// <summary>
    /// Whether a press moves the focus here; false for controls that type into the focused one, like an on-screen keyboard
    /// </summary>
    protected internal virtual bool FocusOnClick => true;

    /// <summary>
    /// Whether a finger dragged here scrolls (true: taps click on release) or drags like a mouse (false); null asks the parent
    /// </summary>
    protected internal virtual bool? PansOnTouch => null;

    /// <summary>
    /// Whether the control edits text while focused, so menu shortcuts without Ctrl or Alt (other than F-keys) don't fire
    /// </summary>
    protected internal virtual bool TakesTextInput => false;

    /// <summary>
    /// Whether Enter goes to this control when focused instead of the window's default button
    /// </summary>
    protected internal virtual bool AcceptsEnter => false;

    /// <summary>
    /// Text shown near the cursor after it rests on the control for half a second; '\n' breaks lines
    /// </summary>
    public string ToolTip { get; set; } = "";

    /// <summary>
    /// Mouse cursor over the control; Default lets the control decide (<see cref="CursorAt"/>), then its parent
    /// </summary>
    public CursorShape Cursor { get; set; }

    /// <summary>
    /// Cursor the control wants at a window point when <see cref="Cursor"/> is Default, e.g. a resize arrow over an edge
    /// </summary>
    protected internal virtual CursorShape CursorAt(Vector2 point) => CursorShape.Default;

    public bool IsHovered { get; internal set; }
    public bool IsPressed { get; internal set; }
    public bool IsFocused { get; internal set; }

    /// <summary>
    /// Matched by <c>#id</c> in stylesheets. Layouts set it from x:Name.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Space-separated classes matched by <c>.class</c> in stylesheets
    /// </summary>
    public string StyleClass { get; set; } = "";

    private static readonly Dictionary<string, string> NoStyles = [];

    /// <summary>
    /// Property name to raw value from the window's stylesheets, set every layout; shared by controls that match the same rules
    /// </summary>
    public IReadOnlyDictionary<string, string> StyleValues { get; internal set; } = NoStyles;

    /// <summary>
    /// Value the window's stylesheets give the property, or the fallback when none does or the text doesn't parse.
    /// Style-able properties return their own value when one was set, and this otherwise.
    /// </summary>
    protected T Styled<T>(string property, T fallback) =>
        StyleValues.TryGetValue(property, out var raw) && Styling.StyleParser<T>.TryParse(raw, out var value)
            ? value
            : fallback;

    /// <summary>
    /// Whether the <c>:name</c> pseudo-class applies; override to add states of your own
    /// </summary>
    protected internal virtual bool HasPseudoClass(string name) => name switch
    {
        "hover" => IsHovered,
        "pressed" => IsPressed,
        "focused" => IsFocused,
        "invalid" => ErrorText.Length > 0 || HasInputError,
        "disabled" => !Enabled,
        _ => false
    };

    /// <summary>
    /// Moves it above its siblings: drawn last and hit first. If docked, it docks after them, inside what they leave.
    /// </summary>
    public void BringToFront() => Parent?.MoveChild(this, toFront: true);

    /// <summary>
    /// Moves it below its siblings: drawn first and hit last. If docked, it docks first, against the parent's edge.
    /// </summary>
    public void SendToBack() => Parent?.MoveChild(this, toFront: false);

    public bool Contains(Vector2 point)
    {
        var pos = AbsolutePosition;
        return point.X >= pos.X && point.Y >= pos.Y && point.X < pos.X + Size.X && point.Y < pos.Y + Size.Y;
    }

    /// <summary>
    /// Topmost enabled and visible control under the point, or null
    /// </summary>
    public virtual Control? HitTest(Vector2 point) => IsVisible && Enabled && Contains(point) ? this : null;

    public void Draw(IRenderContext ctx)
    {
        if (IsVisible)
            OnDraw(ctx);
    }

    /// <summary>
    /// Moves or stretches the control after its parent grew by delta
    /// </summary>
    internal void ApplyAnchor(Vector2 delta)
    {
        var position = Position;
        var size = _anchoredSize;

        AnchorAxis(Anchor.Left, Anchor.Right, delta.X, ref position.X, ref size.X);
        AnchorAxis(Anchor.Top, Anchor.Bottom, delta.Y, ref position.Y, ref size.Y);

        Position = position;
        _anchoredSize = size;
        SetSize(size);
    }

    private void AnchorAxis(Anchor near, Anchor far, float delta, ref float position, ref float size)
    {
        bool toNear = (Anchor & near) != 0;
        bool toFar = (Anchor & far) != 0;

        if (toNear && toFar)
            size += delta;
        else if (toFar)
            position += delta;
        else if (!toNear)
            position += delta / 2;
    }

    private void SetSize(Vector2 value)
    {
        value = Vector2.Max(value, Vector2.Zero);
        if (value == _size)
            return;

        var oldSize = _size;
        _size = value;
        OnResize(oldSize);
    }

    /// <summary>
    /// Called before every frame and when the control opens as a popup. Controls that size themselves set <see cref="Size"/> here.
    /// </summary>
    protected internal virtual void OnLayout(ITextMeasurer text) {}

    /// <summary>
    /// Called every frame
    /// </summary>
    protected internal virtual void OnDraw(IRenderContext ctx) {}

    /// <summary>
    /// Called after the control becomes the window's focused control
    /// </summary>
    protected internal virtual void OnGotFocus() {}

    /// <summary>
    /// Called after the control stops being the window's focused control
    /// </summary>
    protected internal virtual void OnLostFocus() {}

    /// <summary>
    /// Called on each ancestor of a control that lost focus, nearest first
    /// </summary>
    protected internal virtual void OnDescendantLostFocus() {}

    /// <summary>
    /// Called once when the control is created
    /// </summary>
    protected internal virtual void OnCreate() {}

    /// <summary>
    /// Called once when the control is destroyed
    /// </summary>
    protected internal virtual void OnDestroy() {}

    /// <summary>
    /// Called every time <see cref="Size"/> changes
    /// </summary>
    protected internal virtual void OnResize(Vector2 oldSize) {}

    /// <summary>
    /// Called every time the control is enabled after being disabled
    /// </summary>
    protected internal virtual void OnEnable() {}

    /// <summary>
    /// Called every time the control is disabled after being enabled
    /// </summary>
    protected internal virtual void OnDisable() {}

    /// <summary>
    /// Called when a mouse button is pressed over the control
    /// </summary>
    protected internal virtual void OnMouseDown(Vector2 position, MouseButton button) {}

    /// <summary>
    /// Called when a mouse button is released after being pressed over the control, even if the cursor left it
    /// </summary>
    protected internal virtual void OnMouseUp(Vector2 position, MouseButton button) {}

    /// <summary>
    /// Called when the cursor moves over the control, or anywhere while the control is pressed
    /// </summary>
    protected internal virtual void OnMouseMove(Vector2 position) {}

    /// <summary>
    /// Called when the left button is pressed and released over the control
    /// </summary>
    protected internal virtual void OnClick() {}

    /// <summary>
    /// Called on key press while the control has focus
    /// </summary>
    protected internal virtual void OnKeyDown(Key key) {}

    /// <summary>
    /// Called on each ancestor of the focused control, nearest first, before Tab navigation and the default buttons.
    /// Return true to handle the key there; used by containers that edit through child controls.
    /// </summary>
    protected internal virtual bool OnDescendantKeyDown(Key key) => false;

    /// <summary>
    /// Called with typed text while the control has focus
    /// </summary>
    protected internal virtual void OnTextInput(string text) {}

    /// <summary>
    /// Called when the wheel turns over the control. Return true when handled; otherwise the parent gets it.
    /// </summary>
    /// <param name="delta">Notches, positive Y away from the user, positive X to the right</param>
    protected internal virtual bool OnMouseWheel(Vector2 delta) => false;
}
