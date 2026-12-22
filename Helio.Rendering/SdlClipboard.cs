using System.Runtime.InteropServices;
using SDL2;

namespace Helio.Rendering;

/// <summary>
/// System clipboard text. Runtime thread only, after SDL video is initialized.
/// </summary>
public static class SdlClipboard
{
    public static string Text
    {
        get
        {
            nint text = SDL_GetClipboardText();
            try
            {
                return Marshal.PtrToStringUTF8(text) ?? "";
            }
            finally
            {
                SDL_free(text);
            }
        }
        set => SDL.SDL_SetClipboardText(value);
    }

    // SDL2-CS's binding leaves the returned copy allocated and doesn't expose SDL_free
    [DllImport("SDL2.dll")]
    private static extern nint SDL_GetClipboardText();

    [DllImport("SDL2.dll")]
    private static extern void SDL_free(nint memory);
}
