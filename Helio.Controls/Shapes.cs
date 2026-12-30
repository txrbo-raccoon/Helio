using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Shapes IRenderContext doesn't draw itself, built from rectangles
/// </summary>
internal static class Shapes
{
    // shortcut: one rect per pixel row, aliased edges; add a circle primitive to IRenderContext if they look too rough
    public static void FillCircle(IRenderContext ctx, Vector2 center, float radius, Color color)
    {
        for (float y = -radius + 0.5f; y < radius; y++)
        {
            float half = MathF.Sqrt(radius * radius - y * y);
            ctx.FillRect(new Vector2(MathF.Round(center.X - half), MathF.Floor(center.Y + y)), new Vector2(MathF.Round(2 * half), 1), color);
        }
    }

    /// <summary>
    /// Rectangle with round ends, wider than tall
    /// </summary>
    public static void FillPill(IRenderContext ctx, Vector2 position, Vector2 size, Color color)
    {
        float radius = size.Y / 2;
        for (float y = 0; y < size.Y; y++)
        {
            float offset = y + 0.5f - radius;
            float inset = MathF.Round(radius - MathF.Sqrt(MathF.Max(radius * radius - offset * offset, 0)));
            ctx.FillRect(position + new Vector2(inset, y), new Vector2(size.X - 2 * inset, 1), color);
        }
    }

    /// <summary>
    /// Triangle pointing up or down, centered on the point
    /// </summary>
    public static void FillArrow(IRenderContext ctx, Vector2 center, bool up, Color color)
    {
        for (int row = 0; row < 4; row++)
        {
            float y = up ? center.Y - 2 + row : center.Y + 1 - row;
            ctx.FillRect(new Vector2(center.X - row, y), new Vector2(2 * row + 1, 1), color);
        }
    }

    /// <summary>
    /// Triangle pointing left or right, centered on the point
    /// </summary>
    public static void FillSideArrow(IRenderContext ctx, Vector2 center, bool left, Color color)
    {
        for (int column = 0; column < 4; column++)
        {
            float x = left ? center.X - 2 + column : center.X + 1 - column;
            ctx.FillRect(new Vector2(x, center.Y - column), new Vector2(1, 2 * column + 1), color);
        }
    }
}
