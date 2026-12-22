using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Docked bar that resizes the sibling docked to the same edge just before it (WinForms semantics):
/// Panel Dock=Left, then Splitter (Dock=Left by default), then Panel Dock=Fill. Dragging it changes the first panel's width.
/// </summary>
// shortcut: no resize cursor while hovering, SDL2 cursors aren't wired up yet; show SDL_SYSTEM_CURSOR_SIZEWE/NS once they are
public class Splitter : Control
{
    protected internal override bool? PansOnTouch => false;

    private Control? _target;
    private float _dragStart;
    private float _targetStart;
    private float _maxSize;
    private bool _moved;

    public Splitter()
    {
        Dock = DockStyle.Left;
        Size = new Vector2(4, 4);
    }

    /// <summary>
    /// Smallest size the resized control can get
    /// </summary>
    public float MinSize { get; set; } = 25;

    /// <summary>
    /// Smallest room left for the controls docked after the splitter, such as the Fill panel
    /// </summary>
    public float MinExtra { get; set; } = 25;

    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Transparent); set => _backgroundColor = value; }

    /// <summary>
    /// Raised when a drag that changed the size ends
    /// </summary>
    public event EventHandler? SplitterMoved;

    private bool IsHorizontal => Dock is DockStyle.Top or DockStyle.Bottom;

    protected internal override CursorShape CursorAt(Vector2 point) => IsHorizontal ? CursorShape.SizeNS : CursorShape.SizeWE;

    /// <summary>
    /// The visible sibling docked to the same edge right before this splitter, or null
    /// </summary>
    public Control? Target
    {
        get
        {
            if (Parent is null || Dock is DockStyle.None or DockStyle.Fill)
                return null;

            var siblings = Parent.Children;
            for (int i = siblings.ToList().IndexOf(this) - 1; i >= 0; i--)
            {
                if (siblings[i].Dock == Dock && siblings[i].IsVisible)
                    return siblings[i];
            }

            return null;
        }
    }

    private static float Axis(Vector2 v, bool horizontal) => horizontal ? v.Y : v.X;

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        _target = button == MouseButton.Left ? Target : null;
        if (_target is null || Parent is null)
            return;

        _dragStart = Axis(position, IsHorizontal);
        _targetStart = Axis(_target.Size, IsHorizontal);
        // the target can grow into the free space, minus what must stay for the rest
        _maxSize = MathF.Max(_targetStart + Axis(Parent.DockFreeSpace, IsHorizontal) - MinExtra, MinSize);
        _moved = false;
    }

    protected internal override void OnMouseMove(Vector2 position)
    {
        if (_target is null || !IsPressed)
            return;

        float delta = Axis(position, IsHorizontal) - _dragStart;
        // dragging toward the far edge shrinks controls docked to it
        if (Dock is DockStyle.Right or DockStyle.Bottom)
            delta = -delta;

        float size = Math.Clamp(_targetStart + delta, MathF.Min(MinSize, _maxSize), _maxSize);
        _target.Size = IsHorizontal ? new Vector2(_target.Size.X, size) : new Vector2(size, _target.Size.Y);
        _moved |= size != _targetStart;

        // now, so the splitter itself follows the mouse during this same drag
        Parent?.ArrangeDocked();
    }

    protected internal override void OnMouseUp(Vector2 position, MouseButton button)
    {
        if (_target is not null && _moved)
            SplitterMoved?.Invoke(this, EventArgs.Empty);

        _target = null;
    }

    protected internal override void OnDraw(IRenderContext ctx) => ctx.FillRect(AbsolutePosition, Size, BackgroundColor);
}
