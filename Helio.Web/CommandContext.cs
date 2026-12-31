using System.Drawing;
using System.Numerics;
using System.Text.Json;
using Helio.Rendering;

namespace Helio.Web;

/// <summary>
/// Records a frame's drawing as JSON commands for the browser client (index.html), instead of drawing it
/// </summary>
internal sealed class CommandContext(Utf8JsonWriter json, ICanvasMetrics metrics) : IRenderContext
{
    // the browser starts every frame with font 0, the bundled one
    private int _font;

    public string FontFile { get; set; } = "";

    private static float R(float v) => MathF.Round(v, 2);

    private void Rect(string op, Vector2 position, Vector2 size)
    {
        json.WriteStartArray();
        json.WriteStringValue(op);
        json.WriteNumberValue(R(position.X));
        json.WriteNumberValue(R(position.Y));
        json.WriteNumberValue(R(size.X));
        json.WriteNumberValue(R(size.Y));
    }

    public void FillRect(Vector2 position, Vector2 size, Color color)
    {
        Rect("f", position, size);
        json.WriteNumberValue(color.ToArgb());
        json.WriteEndArray();
    }

    public void DrawRect(Vector2 position, Vector2 size, Color color)
    {
        Rect("r", position, size);
        json.WriteNumberValue(color.ToArgb());
        json.WriteEndArray();
    }

    public void DrawLine(Vector2 from, Vector2 to, Color color)
    {
        Rect("l", from, to);
        json.WriteNumberValue(color.ToArgb());
        json.WriteEndArray();
    }

    public void DrawText(string text, Vector2 position, Color color, int fontSize)
    {
        if (text.Length == 0 || color.A == 0)
            return;

        var (ascent, font) = metrics.TextInfo(FontFile, fontSize);
        if (font != _font)
        {
            _font = font;
            json.WriteStartArray();
            json.WriteStringValue("F");
            json.WriteNumberValue(font);
            json.WriteEndArray();
        }

        json.WriteStartArray();
        json.WriteStringValue("t");
        json.WriteStringValue(text);
        json.WriteNumberValue(R(position.X));
        json.WriteNumberValue(R(position.Y) + ascent);
        json.WriteNumberValue(color.ToArgb());
        json.WriteNumberValue(fontSize);
        json.WriteEndArray();
    }

    public void PushClip(Vector2 position, Vector2 size)
    {
        Rect("c", position, size);
        json.WriteEndArray();
    }

    public void PopClip()
    {
        json.WriteStartArray();
        json.WriteStringValue("p");
        json.WriteEndArray();
    }

    /// <summary>
    /// Moves everything drawn after it, for dialogs centered over the window below
    /// </summary>
    public void Origin(Vector2 origin)
    {
        json.WriteStartArray();
        json.WriteStringValue("o");
        json.WriteNumberValue(R(origin.X));
        json.WriteNumberValue(R(origin.Y));
        json.WriteEndArray();
    }

    public Vector2 MeasureText(string text, int fontSize) => metrics.MeasureText(FontFile, text, fontSize);

    public Vector2? ImageSize(string path) => metrics.ImageSize(path);

    public void DrawImage(string path, Vector2 position, Vector2 size)
    {
        if (metrics.ImageSize(path) is null)
            return;

        json.WriteStartArray();
        json.WriteStringValue("i");
        json.WriteStringValue(path);
        json.WriteNumberValue(R(position.X));
        json.WriteNumberValue(R(position.Y));
        json.WriteNumberValue(R(size.X));
        json.WriteNumberValue(R(size.Y));
        json.WriteEndArray();
    }
}
