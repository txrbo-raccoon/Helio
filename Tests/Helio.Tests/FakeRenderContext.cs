using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Tests;

/// <summary>
/// Monospace 8px per char, line height = font size
/// </summary>
internal sealed class FakeRenderContext : IRenderContext
{
    public int Calls { get; private set; }

    public void FillRect(Vector2 position, Vector2 size, Color color) => Calls++;
    public void DrawRect(Vector2 position, Vector2 size, Color color) => Calls++;
    public void DrawLine(Vector2 from, Vector2 to, Color color) => Lines.Add((from, to));
    public List<(Vector2 From, Vector2 To)> Lines { get; } = [];
    public void DrawText(string text, Vector2 position, Color color, int fontSize)
    {
        Calls++;
        Texts.Add((text, position));
        TextFonts.Add(FontFile);
    }

    public string FontFile { get; set; } = "";

    /// <summary>
    /// The font each entry of <see cref="Texts"/> was drawn with
    /// </summary>
    public List<string> TextFonts { get; } = [];
    public Vector2 MeasureText(string text, int fontSize) => new(text.Length * 8, fontSize);

    public List<(string Text, Vector2 Position)> Texts { get; } = [];
    public int ClipDepth { get; private set; }

    public void PushClip(Vector2 position, Vector2 size) => ClipDepth++;
    public void PopClip() => ClipDepth--;

    /// <summary>
    /// Image files that "exist", by file name, with their pixel size
    /// </summary>
    public Dictionary<string, Vector2> KnownImages { get; } = [];
    public List<(string Path, Vector2 Position, Vector2 Size)> Images { get; } = [];

    public Vector2? ImageSize(string path) => KnownImages.TryGetValue(Path.GetFileName(path), out var size) ? size : null;
    public void DrawImage(string path, Vector2 position, Vector2 size) => Images.Add((path, position, size));
}
