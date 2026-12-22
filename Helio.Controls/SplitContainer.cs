using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum Orientation
{
    /// <summary>
    /// Panels stacked, the splitter is a horizontal bar
    /// </summary>
    Horizontal,

    /// <summary>
    /// Panels side by side, the splitter is a vertical bar
    /// </summary>
    Vertical
}

/// <summary>
/// The panel of a <see cref="SplitContainer"/> that keeps its size when the container resizes
/// </summary>
public enum FixedPanel
{
    /// <summary>
    /// Both panels grow and shrink in proportion
    /// </summary>
    None,
    Panel1,
    Panel2
}

/// <summary>
/// One side of a <see cref="SplitContainer"/>. The container sets its position and size.
/// </summary>
public class SplitterPanel : Panel
{
    // the first size comes from the container, not a resize: children keep their declared layout
    protected internal override void OnResize(Vector2 oldSize)
    {
        if (oldSize != Vector2.Zero)
            base.OnResize(oldSize);
    }
}

/// <summary>
/// Two <see cref="SplitterPanel"/> children separated by a draggable bar (WinForms semantics).
/// The first SplitterPanel child is <see cref="Panel1"/>, the second <see cref="Panel2"/>.
/// </summary>
public class SplitContainer : Panel
{
    // the bar drags; the panels say for themselves
    protected internal override bool? PansOnTouch => false;

    public Orientation Orientation { get; set; } = Orientation.Vertical;

    /// <summary>
    /// Size of <see cref="Panel1"/> along the split. Kept within the minimum sizes when applied, so it can be set before Size.
    /// </summary>
    public float SplitterDistance { get; set; } = 100;

    public float SplitterWidth { get; set; } = 4;
    public float Panel1MinSize { get; set; } = 25;
    public float Panel2MinSize { get; set; } = 25;
    public FixedPanel FixedPanel { get; set; }

    private Color? _splitterColor;
    public Color SplitterColor { get => _splitterColor ?? Styled(nameof(SplitterColor), Color.Transparent); set => _splitterColor = value; }

    /// <summary>
    /// Raised when a drag that moved the splitter ends
    /// </summary>
    public event EventHandler? SplitterMoved;

    public SplitterPanel? Panel1 => Children.OfType<SplitterPanel>().ElementAtOrDefault(0);
    public SplitterPanel? Panel2 => Children.OfType<SplitterPanel>().ElementAtOrDefault(1);

    private bool _dragging;
    private bool _moved;
    private float _grabOffset;

    private bool IsVertical => Orientation == Orientation.Vertical;
    private static float Axis(Vector2 v, bool vertical) => vertical ? v.X : v.Y;
    private float Length => Axis(Size, IsVertical);

    // Panel1's minimum wins when both can't fit
    private float Distance => MathF.Max(MathF.Min(SplitterDistance, Length - SplitterWidth - Panel2MinSize), Panel1MinSize);

    /// <summary>
    /// The bar, relative to the container
    /// </summary>
    public (Vector2 Position, Vector2 Size) SplitterBounds => IsVertical
        ? (new Vector2(Distance, 0), new Vector2(SplitterWidth, Size.Y))
        : (new Vector2(0, Distance), new Vector2(Size.X, SplitterWidth));

    /// <summary>
    /// Whether the point (window coordinates) is on the bar
    /// </summary>
    protected internal override CursorShape CursorAt(Vector2 point) =>
        !IsOnSplitter(point) ? CursorShape.Default : IsVertical ? CursorShape.SizeWE : CursorShape.SizeNS;

    public bool IsOnSplitter(Vector2 point)
    {
        var local = point - AbsolutePosition;
        var (pos, size) = SplitterBounds;
        return local.X >= pos.X && local.Y >= pos.Y && local.X < pos.X + size.X && local.Y < pos.Y + size.Y;
    }

    private void Arrange()
    {
        float distance = Distance;
        float rest = MathF.Max(Length - distance - SplitterWidth, 0);

        if (Panel1 is { } first)
        {
            first.Position = Vector2.Zero;
            first.Size = IsVertical ? new Vector2(distance, Size.Y) : new Vector2(Size.X, distance);
        }

        if (Panel2 is { } second)
        {
            second.Position = IsVertical ? new Vector2(distance + SplitterWidth, 0) : new Vector2(0, distance + SplitterWidth);
            second.Size = IsVertical ? new Vector2(rest, Size.Y) : new Vector2(Size.X, rest);
        }
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        Arrange();
        base.OnLayout(text);
    }

    protected internal override void OnResize(Vector2 oldSize)
    {
        base.OnResize(oldSize);

        // the first size is the declared one, not a resize
        float oldLength = Axis(oldSize, IsVertical);
        if (oldLength > 0)
        {
            if (FixedPanel == FixedPanel.Panel2)
                SplitterDistance += Length - oldLength;
            else if (FixedPanel == FixedPanel.None)
                SplitterDistance *= Length / oldLength;
        }

        Arrange();
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button != MouseButton.Left || !IsOnSplitter(position))
            return;

        _dragging = true;
        _moved = false;
        _grabOffset = Axis(position - AbsolutePosition, IsVertical) - Distance;
    }

    protected internal override void OnMouseMove(Vector2 position)
    {
        if (!_dragging || !IsPressed)
            return;

        float old = Distance;
        SplitterDistance = Axis(position - AbsolutePosition, IsVertical) - _grabOffset;
        SplitterDistance = Distance;
        _moved |= SplitterDistance != old;
        Arrange();
    }

    protected internal override void OnMouseUp(Vector2 position, MouseButton button)
    {
        if (_dragging && _moved)
            SplitterMoved?.Invoke(this, EventArgs.Empty);

        _dragging = false;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);

        var (pos, size) = SplitterBounds;
        ctx.FillRect(AbsolutePosition + pos, size, SplitterColor);
    }
}
