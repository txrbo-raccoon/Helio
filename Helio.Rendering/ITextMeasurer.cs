using System.Numerics;

namespace Helio.Rendering;

/// <summary>
/// Text metrics without drawing, used by the layout pass outside a frame
/// </summary>
public interface ITextMeasurer
{
    /// <summary>
    /// Returns the rendered text size. Y is the font line height, even for empty strings.
    /// </summary>
    Vector2 MeasureText(string text, int fontSize);
}
