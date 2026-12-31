using System.Numerics;
using System.Runtime.InteropServices;
using Helio.Controls;
using Helio.Rendering;
using SDL2;

namespace Helio.Web;

/// <summary>
/// Text and image sizes measured on the server with SDL2_ttf/SDL2_image, so layout matches the font the browser draws with.
/// Shared by every session, hence the lock.
/// </summary>
internal static class ServerMetrics
{
    private sealed class Adapter : ICanvasMetrics
    {
        public Vector2 MeasureText(string font, string text, int size) => ServerMetrics.MeasureText(font, text, size);
        public (int Ascent, int FontId) TextInfo(string font, int size) => ServerMetrics.TextInfo(font, size);
        public Vector2? ImageSize(string path) => ServerMetrics.ImageSize(path);
    }

    /// <summary>
    /// These metrics for <see cref="CommandContext"/>
    /// </summary>
    public static readonly ICanvasMetrics Canvas = new Adapter();

    private static readonly Lock Gate = new();
    private static readonly Dictionary<(string Path, int Size), nint> Fonts = [];
    private static readonly Dictionary<(string Path, string Text, int Size), int> Widths = [];
    private static readonly Dictionary<string, Vector2?> Images = [];
    // every font file opened, by the id the browser loads it with; 0 is the bundled Noto Sans
    private static readonly List<string> FontFiles = [];
    // fonts that failed to open, so they fall back to the bundled one without retrying
    private static readonly HashSet<string> BadFonts = [];
    private static bool _ready;

    private static void EnsureReady()
    {
        if (_ready)
            return;

        SdlLibraries.Register();
        if (SDL_ttf.TTF_Init() < 0)
            throw new InvalidOperationException($"Couldn't initialize SDL_TTF: {SDL.SDL_GetError()}");
        FontFiles.Add(BundledFont());
        _ready = true;
    }

    // SDL_ttf opens fonts from files, so the embedded one is written out once per machine
    private static string BundledFont()
    {
        using var font = typeof(ServerMetrics).Assembly.GetManifestResourceStream("helio.ttf")!;
        var path = Path.Combine(Path.GetTempPath(), "helio-web-NotoSans-Regular-2.015.ttf");
        if (new FileInfo(path) is { Exists: true } file && file.Length == font.Length)
            return path;

        // written aside and moved, so another server starting at the same time never reads half a file
        var partial = $"{path}.{Environment.ProcessId}";
        using (var output = File.Create(partial))
            font.CopyTo(output);
        File.Move(partial, path, overwrite: true);
        return path;
    }

    // the file a window's FontFile draws with: the bundled font when it is empty or unreadable
    private static string Resolve(string file) => file.Length == 0 || BadFonts.Contains(file) ? FontFiles[0] : file;

    private static nint Font(string file, int size)
    {
        var path = Resolve(file);
        if (Fonts.TryGetValue((path, size), out var font))
            return font;

        font = SDL_ttf.TTF_OpenFont(path, size);
        if (font == 0 && path != FontFiles[0])
        {
            BadFonts.Add(path);
            return Font(file, size);
        }

        if (font == 0)
            throw new InvalidOperationException($"Couldn't open font '{path}' at size {size}: {SDL.SDL_GetError()}");

        Fonts[(path, size)] = font;
        if (!FontFiles.Contains(path))
            FontFiles.Add(path);
        return font;
    }

    public static Vector2 MeasureText(string file, string text, int size)
    {
        lock (Gate)
        {
            EnsureReady();
            var font = Font(file, size);
            var key = (Resolve(file), text, size);
            if (!Widths.TryGetValue(key, out int width))
            {
                // shortcut: clears the whole cache when it grows, an LRU if many sessions show varied text
                if (Widths.Count > 20000)
                    Widths.Clear();
                if (text.Length > 0)
                    SDL_ttf.TTF_SizeUTF8(font, text, out width, out _);
                Widths[key] = width;
            }

            return new Vector2(width, SDL_ttf.TTF_FontHeight(font));
        }
    }

    /// <summary>
    /// Pixels from the line top to the baseline (the browser draws text on its baseline), and the font's id for the browser
    /// </summary>
    public static (int Ascent, int FontId) TextInfo(string file, int size)
    {
        lock (Gate)
        {
            EnsureReady();
            int ascent = SDL_ttf.TTF_FontAscent(Font(file, size));
            return (ascent, FontFiles.IndexOf(Resolve(file)));
        }
    }

    /// <summary>
    /// The file behind a font id some window drew with; null for any other id
    /// </summary>
    public static string? FontFile(int id)
    {
        lock (Gate)
        {
            EnsureReady();
            return id >= 0 && id < FontFiles.Count ? FontFiles[id] : null;
        }
    }

    public static Vector2? ImageSize(string path)
    {
        lock (Gate)
        {
            if (Images.TryGetValue(path, out var size))
                return size;

            EnsureReady();
            var surface = SDL_image.IMG_Load(Assets.Resolve(path));
            if (surface != 0)
            {
                var s = Marshal.PtrToStructure<SDL.SDL_Surface>(surface);
                size = new Vector2(s.w, s.h);
                SDL.SDL_FreeSurface(surface);
            }

            Images[path] = size;
            return size;
        }
    }

    /// <summary>
    /// The file behind an image path some window loaded; anything else is refused, so the browser can't read arbitrary files
    /// </summary>
    public static string? ImageFile(string path)
    {
        lock (Gate)
            return Images.TryGetValue(path, out var size) && size is not null ? Assets.Resolve(path) : null;
    }
}
