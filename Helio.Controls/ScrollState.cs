using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Scroll offset and scrollbars shared by scrollable controls. Bars take space from the right and bottom of the
/// viewport; what remains is the client area the content shows in.
/// </summary>
internal sealed class ScrollState
{
    public const float BarSize = 10;
    public const float WheelStep = 40;
    private const float MinThumb = 20;


    private int _dragAxis = -1;

    public Vector2 Offset { get; private set; }

    public bool IsDragging => _dragAxis >= 0;

    /// <summary>
    /// Viewport minus the bars the content needs
    /// </summary>
    public static Vector2 Client(Vector2 content, Vector2 viewport)
    {
        // a bar shrinks the other axis, which can make the other bar necessary too
        bool vertical = content.Y > viewport.Y;
        bool horizontal = content.X > viewport.X - (vertical ? BarSize : 0);
        vertical = content.Y > viewport.Y - (horizontal ? BarSize : 0);

        return Vector2.Max(viewport - new Vector2(vertical ? BarSize : 0, horizontal ? BarSize : 0), Vector2.Zero);
    }

    public void Clamp(Vector2 content, Vector2 viewport) =>
        Offset = Vector2.Clamp(Offset, Vector2.Zero, Vector2.Max(content - Client(content, viewport), Vector2.Zero));

    /// <returns>True when the offset moved, so unmoved wheels bubble to the parent</returns>
    public bool Wheel(Vector2 delta, Vector2 content, Vector2 viewport)
    {
        var old = Offset;
        Offset += new Vector2(delta.X, -delta.Y) * WheelStep;
        Clamp(content, viewport);
        return Offset != old;
    }

    /// <summary>
    /// Scrolls the minimum needed to show the span [start, end) on one axis
    /// </summary>
    public void ScrollIntoView(int axis, float start, float end, Vector2 content, Vector2 viewport)
    {
        var client = Client(content, viewport);
        var offset = Offset;

        if (start < offset[axis])
            offset[axis] = start;
        else if (end > offset[axis] + client[axis])
            offset[axis] = end - client[axis];

        Offset = offset;
        Clamp(content, viewport);
    }

    /// <returns>True when the press hit a bar; it then drags until <see cref="MouseUp"/></returns>
    public bool MouseDown(Vector2 point, Vector2 position, Vector2 viewport, Vector2 content)
    {
        for (int axis = 1; axis >= 0; axis--)
        {
            if (Bar(axis, position, viewport, content) is { } bar && Inside(point, bar.Position, bar.Size))
            {
                _dragAxis = axis;
                MouseMove(point, position, viewport, content);
                return true;
            }
        }

        return false;
    }

    public void MouseMove(Vector2 point, Vector2 position, Vector2 viewport, Vector2 content)
    {
        if (_dragAxis < 0)
            return;

        int axis = _dragAxis;
        var client = Client(content, viewport);
        float thumb = ThumbLength(axis, client, content);
        float free = client[axis] - thumb;
        if (free <= 0)
            return;

        // the thumb's center follows the cursor
        var offset = Offset;
        offset[axis] = (point[axis] - position[axis] - thumb / 2) / free * (content[axis] - client[axis]);
        Offset = offset;
        Clamp(content, viewport);
    }

    public void MouseUp() => _dragAxis = -1;

    public void Draw(IRenderContext ctx, Vector2 position, Vector2 viewport, Vector2 content, Color trackColor, Color thumbColor)
    {
        var client = Client(content, viewport);

        for (int axis = 0; axis < 2; axis++)
        {
            if (Bar(axis, position, viewport, content) is not { } bar)
                continue;

            ctx.FillRect(bar.Position, bar.Size, trackColor);

            float thumb = ThumbLength(axis, client, content);
            float progress = Offset[axis] / (content[axis] - client[axis]);
            var thumbPos = bar.Position;
            var thumbSize = bar.Size;
            thumbPos[axis] += progress * (client[axis] - thumb);
            thumbSize[axis] = thumb;
            ctx.FillRect(thumbPos, thumbSize, thumbColor);
        }

        // corner between both bars
        if (client.X < viewport.X && client.Y < viewport.Y)
            ctx.FillRect(position + client, viewport - client, trackColor);
    }

    /// <summary>
    /// Bar rectangle for an axis (0 = horizontal, 1 = vertical), or null when the content fits
    /// </summary>
    private static (Vector2 Position, Vector2 Size)? Bar(int axis, Vector2 position, Vector2 viewport, Vector2 content)
    {
        // the vertical bar takes width, the horizontal one height
        var client = Client(content, viewport);
        if (client[1 - axis] >= viewport[1 - axis])
            return null;

        // bars run along the client edge, leaving the corner to neither
        return axis == 1
            ? (position + new Vector2(client.X, 0), new Vector2(viewport.X - client.X, client.Y))
            : (position + new Vector2(0, client.Y), new Vector2(client.X, viewport.Y - client.Y));
    }

    private static float ThumbLength(int axis, Vector2 client, Vector2 content) =>
        MathF.Min(client[axis], MathF.Max(MinThumb, client[axis] / content[axis] * client[axis]));

    private static bool Inside(Vector2 point, Vector2 position, Vector2 size) =>
        point.X >= position.X && point.Y >= position.Y && point.X < position.X + size.X && point.Y < position.Y + size.Y;
}
