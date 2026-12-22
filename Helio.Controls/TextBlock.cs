using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum TextAlign
{
    Left,
    Center,
    Right
}

/// <summary>
/// Text with '\n' line breaks, measured and drawn line by line (SDL_ttf draws one line at a time)
/// </summary>
internal static class TextBlock
{
    public static Vector2 Measure(ITextMeasurer measurer, string text, int fontSize)
    {
        var size = Vector2.Zero;
        foreach (var line in text.Split('\n'))
        {
            var measured = measurer.MeasureText(line, fontSize);
            size = new Vector2(MathF.Max(size.X, measured.X), size.Y + measured.Y);
        }

        return size;
    }

    /// <summary>
    /// Draws the lines from the top, each aligned within the width
    /// </summary>
    public static void Draw(IRenderContext ctx, string text, Vector2 position, float width, int fontSize, Color color, TextAlign align)
    {
        float y = position.Y;
        foreach (var line in text.Split('\n'))
        {
            var measured = ctx.MeasureText(line, fontSize);
            float x = align switch
            {
                TextAlign.Center => position.X + (width - measured.X) / 2,
                TextAlign.Right => position.X + width - measured.X,
                _ => position.X
            };
            ctx.DrawText(line, new Vector2(x, y), color, fontSize);
            y += measured.Y;
        }
    }
}
