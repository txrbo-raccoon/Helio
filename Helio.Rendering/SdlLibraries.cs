using System.Reflection;
using System.Runtime.InteropServices;
using SDL2;

namespace Helio.Rendering;

/// <summary>
/// SDL2-CS and Helio.Rendering import "SDL2.dll", "SDL2_ttf.dll" and "SDL2_image.dll", names .NET never maps to the Linux/macOS/Android ones.
/// </summary>
public static class SdlLibraries
{
    private static int _registered;

    /// <summary>
    /// Must run before the first SDL call. Safe to call more than once.
    /// </summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 0)
        {
            NativeLibrary.SetDllImportResolver(typeof(SDL).Assembly, Resolve);
            NativeLibrary.SetDllImportResolver(typeof(SdlLibraries).Assembly, Resolve);
        }
    }

    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (OperatingSystem.IsAndroid())
            return NativeLibrary.TryLoad($"lib{Path.GetFileNameWithoutExtension(name)}.so", assembly, searchPath, out var library) ? library : 0;

        string? file = (name, OperatingSystem.IsLinux(), OperatingSystem.IsMacOS()) switch
        {
            ("SDL2.dll", true, _) => "libSDL2-2.0.so.0",
            ("SDL2_ttf.dll", true, _) => "libSDL2_ttf-2.0.so.0",
            ("SDL2_image.dll", true, _) => "libSDL2_image-2.0.so.0",
            ("SDL2.dll", _, true) => "libSDL2-2.0.0.dylib",
            ("SDL2_ttf.dll", _, true) => "libSDL2_ttf-2.0.0.dylib",
            ("SDL2_image.dll", _, true) => "libSDL2_image-2.0.0.dylib",
            _ => null
        };

        // 0 falls back to the default probing, which already works on Windows
        return file is not null && NativeLibrary.TryLoad(file, assembly, searchPath, out var handle) ? handle : 0;
    }
}
