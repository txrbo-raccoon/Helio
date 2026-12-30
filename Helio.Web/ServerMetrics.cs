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
    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, nint> Fonts = [];
    private static readonly Dictionary<(string, int), int> Widths = [];
    private static readonly Dictionary<string, Vector2?> Images = [];
    private static bool _ready;

    private static void EnsureReady()
    {
        if (_ready)
            return;

        SdlLibraries.Register();
        if (SDL_ttf.TTF_Init() < 0)
            throw new InvalidOperationException($"Couldn't initialize SDL_TTF: {SDL.SDL_GetError()}");
        _ready = true;
    }

    private static nint Font(int size)
    {
        if (!Fonts.TryGetValue(size, out var font))
        {
            font = SDL_ttf.TTF_OpenFont(SdlRenderContext.FontPath, size);
            if (font == 0)
                throw new InvalidOperationException($"Couldn't open font '{SdlRenderContext.FontPath}' at size {size}: {SDL.SDL_GetError()}");
            Fonts[size] = font;
        }

        return font;
    }

    public static Vector2 MeasureText(string text, int size)
    {
        lock (Gate)
        {
            EnsureReady();
            var font = Font(size);
            if (!Widths.TryGetValue((text, size), out int width))
            {
                // shortcut: clears the whole cache when it grows, an LRU if many sessions show varied text
                if (Widths.Count > 20000)
                    Widths.Clear();
                if (text.Length > 0)
                    SDL_ttf.TTF_SizeUTF8(font, text, out width, out _);
                Widths[(text, size)] = width;
            }

            return new Vector2(width, SDL_ttf.TTF_FontHeight(font));
        }
    }

    /// <summary>
    /// Pixels from the line top to the baseline: the browser draws text on its baseline
    /// </summary>
    public static int Ascent(int size)
    {
        lock (Gate)
        {
            EnsureReady();
            return SDL_ttf.TTF_FontAscent(Font(size));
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
