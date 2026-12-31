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

    /// <summary>
    /// TTF file for the text measured or drawn after it; empty means the default font. A window sets it to its own around its layout and drawing.
    /// </summary>
    string FontFile { get => ""; set { } }
}
