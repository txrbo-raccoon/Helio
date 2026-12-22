using System.Drawing;
using System.Numerics;

namespace Helio.Rendering;

/// <summary>
/// Drawing surface handed to controls every frame, one per window. Coordinates are window pixels.
/// </summary>
public interface IRenderContext : ITextMeasurer
{
    void FillRect(Vector2 position, Vector2 size, Color color);

    /// <summary>
    /// Draws a 1px outline
    /// </summary>
    void DrawRect(Vector2 position, Vector2 size, Color color);

    /// <summary>
    /// Draws a straight 1-unit line between the points
    /// </summary>
    void DrawLine(Vector2 from, Vector2 to, Color color);

    /// <summary>
    /// Draws text with its top-left corner at position. Must accept empty strings.
    /// </summary>
    void DrawText(string text, Vector2 position, Color color, int fontSize);

    /// <summary>
    /// Restricts drawing to the rectangle, intersected with the current clip. Pair every call with <see cref="PopClip"/>.
    /// </summary>
    void PushClip(Vector2 position, Vector2 size);

    void PopClip();

    /// <summary>
    /// Pixel size of the image file, or null when it can't be loaded. Images are loaded once per path and cached.
    /// </summary>
    Vector2? ImageSize(string path);

    /// <summary>
    /// Draws the image stretched to the rectangle. Does nothing when it can't be loaded.
    /// </summary>
    void DrawImage(string path, Vector2 position, Vector2 size);
}
