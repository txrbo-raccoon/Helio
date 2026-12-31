using System.Drawing;
using System.Numerics;
using SDL2;
using static SDL2.SDL;

namespace Helio.Rendering;

public sealed class SdlRenderContext : IRenderContext, IDisposable
{
    /// <summary>
    /// TTF file used for all text. Defaults to a system font; set it before the first window opens to bundle your own.
    /// </summary>
    public static string FontPath { get; set; } =
        OperatingSystem.IsWindows() ? @"C:\Windows\Fonts\segoeui.ttf" :
        OperatingSystem.IsAndroid() ? "/system/fonts/Roboto-Regular.ttf" :
        OperatingSystem.IsMacOS() ? "/System/Library/Fonts/Supplemental/Arial.ttf" :
        LinuxFont();

    // distros put the same fonts in different folders (Debian truetype/dejavu, Arch TTF, Fedora dejavu-sans-fonts); fontconfig knows the rest
    private static string LinuxFont()
    {
        string[] candidates =
        [
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/TTF/DejaVuSans.ttf",
            "/usr/share/fonts/dejavu-sans-fonts/DejaVuSans.ttf",
            "/usr/share/fonts/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/noto/NotoSans-Regular.ttf",
            "/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf",
            "/usr/share/fonts/google-noto/NotoSans-Regular.ttf",
            "/usr/share/fonts/liberation/LiberationSans-Regular.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        ];

        foreach (var path in candidates)
            if (File.Exists(path))
                return path;

        try
        {
            using var fc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("fc-match", ["-f", "%{file}", "sans-serif:style=Regular"])
            {
                RedirectStandardOutput = true,
                UseShellExecute = false
            });
            if (fc is not null)
            {
                string path = fc.StandardOutput.ReadToEnd().Trim();
                fc.WaitForExit();
                if (File.Exists(path))
                    return path;
            }
        }
        catch (Exception)
        {
            // no fontconfig: the error will name the most common path
        }

        return candidates[0];
    }

    private nint _renderer;
    private readonly Dictionary<(string Path, int Size), nint> _fonts = [];
    // font files that failed to open, so they fall back to FontPath without retrying every frame
    private readonly HashSet<string> _badFonts = [];
    private readonly Stack<SDL_Rect> _clips = new();
    // texture 0 marks a path that failed, so it isn't retried every frame
    private readonly Dictionary<string, (nint Texture, int Width, int Height)> _images = [];

    // text measured or drawn recently, by pixel font size; the texture is white and tinted per draw, so colors share it
    private sealed class TextEntry
    {
        public int Width;
        public nint Texture;
        public int TextureWidth;
        public int TextureHeight;
        public long LastUsed;
    }

    private const int MaxTexts = 1024;
    private readonly Dictionary<(string Font, string Text, int Size), TextEntry> _texts = [];
    private long _frame;

    /// <summary>
    /// Pixels per unit: everything drawn is multiplied by it, and text is rasterized at the scaled size so it stays sharp
    /// </summary>
    public float Scale { get; set; } = 1;

    /// <summary>
    /// Pixels added to everything drawn, to place a window inside another's native one
    /// </summary>
    // not SDL's viewport: SDL rewrites finger coordinates with it, on Android from another thread and so even mid-frame
    public Vector2 Origin { get; set; }

    /// <inheritdoc />
    public string FontFile { get; set; } = "";

    private string CurrentFont => FontFile.Length > 0 && !_badFonts.Contains(FontFile) ? FontFile : FontPath;

    public SdlRenderContext(nint renderer) => SetRenderer(renderer);

    internal void SetRenderer(nint renderer)
    {
        _renderer = renderer;
        SDL_SetRenderDrawBlendMode(renderer, SDL_BlendMode.SDL_BLENDMODE_BLEND);
    }

    public void FillRect(Vector2 position, Vector2 size, Color color)
    {
        var rect = ToRect(position, size);
        SetColor(color);
        SDL_RenderFillRect(_renderer, ref rect);
    }

    // lines as thick as one unit, so borders keep their weight when scaled
    public void DrawRect(Vector2 position, Vector2 size, Color color)
    {
        var rect = ToRect(position, size);
        int line = Math.Max(1, (int)Scale);
        SetColor(color);
        if (rect.w <= 2 * line || rect.h <= 2 * line)
        {
            SDL_RenderFillRect(_renderer, ref rect);
            return;
        }

        var top = rect with { h = line };
        var bottom = rect with { y = rect.y + rect.h - line, h = line };
        var left = rect with { y = rect.y + line, w = line, h = rect.h - 2 * line };
        var right = left with { x = rect.x + rect.w - line };
        SDL_RenderFillRect(_renderer, ref top);
        SDL_RenderFillRect(_renderer, ref bottom);
        SDL_RenderFillRect(_renderer, ref left);
        SDL_RenderFillRect(_renderer, ref right);
    }

    // a thicker line is drawn as parallel 1-pixel lines
    public void DrawLine(Vector2 from, Vector2 to, Color color)
    {
        SetColor(color);
        var a = from * Scale + Origin;
        var b = to * Scale + Origin;
        int thickness = Math.Max(1, (int)Scale);
        var normal = b == a ? Vector2.Zero : Vector2.Normalize(new Vector2(a.Y - b.Y, b.X - a.X));
        for (int i = 0; i < thickness; i++)
        {
            var offset = normal * (i - (thickness - 1) / 2f);
            SDL_RenderDrawLine(_renderer, (int)MathF.Round(a.X + offset.X), (int)MathF.Round(a.Y + offset.Y),
                (int)MathF.Round(b.X + offset.X), (int)MathF.Round(b.Y + offset.Y));
        }
    }

    public void DrawText(string text, Vector2 position, Color color, int fontSize)
    {
        // TTF fails on zero-width text
        if (text.Length == 0 || color.A == 0)
            return;

        int size = Scaled(fontSize);
        var entry = Text(text, size);
        if (entry.Texture == 0)
        {
            var surface = SDL_ttf.TTF_RenderUTF8_Blended(GetFont(size), text, new SDL_Color { r = 255, g = 255, b = 255, a = 255 });
            if (surface == 0)
                throw new InvalidOperationException($"Couldn't render text: {SDL_GetError()}");

            entry.Texture = SDL_CreateTextureFromSurface(_renderer, surface);
            SDL_FreeSurface(surface);
            if (entry.Texture == 0)
                throw new InvalidOperationException($"Couldn't create text texture: {SDL_GetError()}");

            SDL_QueryTexture(entry.Texture, out _, out _, out entry.TextureWidth, out entry.TextureHeight);
        }

        SDL_SetTextureColorMod(entry.Texture, color.R, color.G, color.B);
        SDL_SetTextureAlphaMod(entry.Texture, color.A);

        var rect = new SDL_Rect
        {
            x = (int)MathF.Round(position.X * Scale + Origin.X), y = (int)MathF.Round(position.Y * Scale + Origin.Y), w = entry.TextureWidth, h = entry.TextureHeight
        };
        SDL_RenderCopy(_renderer, entry.Texture, 0, ref rect);
    }

    private TextEntry Text(string text, int size)
    {
        var font = GetFont(size);
        var key = (CurrentFont, text, size);
        if (!_texts.TryGetValue(key, out var entry))
        {
            entry = new TextEntry();
            if (text.Length > 0)
                SDL_ttf.TTF_SizeUTF8(font, text, out entry.Width, out _);
            _texts[key] = entry;
        }

        entry.LastUsed = _frame;
        return entry;
    }

    /// <summary>
    /// Called after each frame: past <see cref="MaxTexts"/> cached texts, the ones the frame didn't use are freed
    /// </summary>
    public void EndFrame()
    {
        if (_texts.Count > MaxTexts)
        {
            foreach (var (key, entry) in _texts.Where(x => x.Value.LastUsed < _frame).ToList())
            {
                if (entry.Texture != 0)
                    SDL_DestroyTexture(entry.Texture);
                _texts.Remove(key);
            }
        }

        _frame++;
    }

    public Vector2 MeasureText(string text, int fontSize)
    {
        int size = Scaled(fontSize);
        // line height, not glyph height, so empty and non-empty text align
        return new Vector2(Text(text, size).Width, SDL_ttf.TTF_FontHeight(GetFont(size))) / Scale;
    }

    public void PushClip(Vector2 position, Vector2 size)
    {
        var rect = ToRect(position, size);

        if (_clips.TryPeek(out var current) && SDL_IntersectRect(ref current, ref rect, out var intersection) == SDL_bool.SDL_TRUE)
            rect = intersection;
        else if (_clips.Count > 0)
            rect = default; // no overlap: clip everything

        _clips.Push(rect);
        SDL_RenderSetClipRect(_renderer, ref rect);
    }

    public void PopClip()
    {
        _clips.Pop();

        if (_clips.TryPeek(out var rect))
            SDL_RenderSetClipRect(_renderer, ref rect);
        else
            SDL_RenderSetClipRect(_renderer, 0);
    }

    public Vector2? ImageSize(string path) => LoadImage(path) is (not 0, var w, var h) ? new Vector2(w, h) : null;

    public void DrawImage(string path, Vector2 position, Vector2 size)
    {
        var (texture, _, _) = LoadImage(path);
        if (texture == 0)
            return;

        var rect = ToRect(position, size);
        SDL_RenderCopy(_renderer, texture, 0, ref rect);
    }

    // shortcut: cached per path for the window's lifetime, so a file changed on disk shows after reopening; watch files if live reload matters
    private (nint Texture, int Width, int Height) LoadImage(string path)
    {
        if (_images.TryGetValue(path, out var image))
            return image;

        try
        {
            var surface = SDL_image.IMG_Load(path);
            if (surface != 0)
            {
                var texture = SDL_CreateTextureFromSurface(_renderer, surface);
                SDL_FreeSurface(surface);
                SDL_QueryTexture(texture, out _, out _, out int w, out int h);
                image = (texture, w, h);
            }
        }
        catch (DllNotFoundException)
        {
            // without SDL2_image every image shows its placeholder instead of crashing the app
        }

        _images[path] = image;
        return image;
    }

    // they belong to the renderer; drawing makes them again
    internal void ReleaseTextures()
    {
        foreach (var (texture, _, _) in _images.Values)
        {
            if (texture != 0)
                SDL_DestroyTexture(texture);
        }

        _images.Clear();

        foreach (var entry in _texts.Values)
        {
            if (entry.Texture != 0)
                SDL_DestroyTexture(entry.Texture);
        }

        _texts.Clear();
    }

    public void Dispose()
    {
        ReleaseTextures();

        foreach (var font in _fonts.Values)
            SDL_ttf.TTF_CloseFont(font);

        _fonts.Clear();
    }

    private nint GetFont(int size)
    {
        var path = CurrentFont;
        if (_fonts.TryGetValue((path, size), out var font))
            return font;

        font = SDL_ttf.TTF_OpenFont(path, size);
        if (font == 0 && path != FontPath)
        {
            // an app's font that can't be read shows the default one instead of stopping the app
            _badFonts.Add(path);
            return GetFont(size);
        }

        if (font == 0)
            throw new InvalidOperationException($"Couldn't open font '{path}' at size {size}: {SDL_GetError()}");

        _fonts[(path, size)] = font;
        return font;
    }

    private int Scaled(int fontSize) => Math.Max(1, (int)MathF.Round(fontSize * Scale));

    private void SetColor(Color color) => SDL_SetRenderDrawColor(_renderer, color.R, color.G, color.B, color.A);

    // edges are rounded separately, so neighbouring rects meet without gaps at fractional scales
    private SDL_Rect ToRect(Vector2 position, Vector2 size)
    {
        int x = (int)MathF.Round(position.X * Scale + Origin.X), y = (int)MathF.Round(position.Y * Scale + Origin.Y);
        return new SDL_Rect
        {
            x = x,
            y = y,
            w = Math.Max((int)MathF.Round((position.X + size.X) * Scale + Origin.X) - x, 0),
            h = Math.Max((int)MathF.Round((position.Y + size.Y) * Scale + Origin.Y) - y, 0)
        };
    }
}
