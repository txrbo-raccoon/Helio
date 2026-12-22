using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Panel whose children can extend past its bounds; wheel and scrollbars move them
/// </summary>
public class ScrollPanel : Panel
{
    protected internal override bool? PansOnTouch => true;

    private readonly ScrollState _scroll = new();

    public Vector2 ScrollOffset => _scroll.Offset;

    /// <summary>
    /// Bounding size of the visible children, the area the scrollbars cover
    /// </summary>
    public Vector2 ContentSize
    {
        get
        {
            var size = Vector2.Zero;

            foreach (var child in Children)
            {
                if (child.IsVisible)
                    size = Vector2.Max(size, child.Position + child.Size);
            }

            return size;
        }
    }

    protected internal override Vector2 ContentOffset => -_scroll.Offset;

    protected internal override Vector2 ClientSize => ScrollState.Client(ContentSize, Size);

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var content = ContentSize;
        _scroll.Clamp(content, Size);

        base.OnDraw(ctx);
        _scroll.Draw(ctx, AbsolutePosition, Size, content, Styled("ScrollbarTrackColor", Color.Empty), Styled("ScrollbarThumbColor", Color.Empty));
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button == MouseButton.Left)
            _scroll.MouseDown(position, AbsolutePosition, Size, ContentSize);
    }

    protected internal override void OnMouseMove(Vector2 position) => _scroll.MouseMove(position, AbsolutePosition, Size, ContentSize);

    protected internal override void OnMouseUp(Vector2 position, MouseButton button) => _scroll.MouseUp();

    protected internal override bool OnMouseWheel(Vector2 delta) => _scroll.Wheel(delta, ContentSize, Size);
}
