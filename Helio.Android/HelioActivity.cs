using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Android.Content.Res;
using Android.OS;
using Android.Views;
using Android.Window;
using Org.Libsdl.App;

namespace Helio.Core;

/// <summary>
/// Android entry point: derive from it, mark the class with [Activity(MainLauncher = true)] and return the app's window.
/// Files in the project's Assets/helio folder are found by <see cref="Helio.Controls.Assets"/> (images, stylesheets, texts).
/// </summary>
public abstract class HelioActivity : SDLActivity
{
    // Android's own assets (webkit, images) sit in the root folder, so Helio's have theirs
    private const string AssetFolder = "helio";

    private static HelioActivity? _current;
    private static HelioRuntime? _runtime;

    /// <summary>
    /// Makes the app's main window. Runs on the Helio thread; the window fills the screen whatever its Size.
    /// </summary>
    protected abstract Helio.Controls.Window CreateWindow();

    protected override unsafe void OnCreate(Bundle? savedInstanceState)
    {
        // before SDL starts its thread, which calls Main
        _current = this;
        HelioSetMain(&Main);
        SystemTheme.Detector = () => (Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;
        base.OnCreate(savedInstanceState);
        // SDL's view, which only gets what the system didn't already keep it out of
        MLayout?.SetOnApplyWindowInsetsListener(new InsetsListener());
        // Android tints the whole focused view after a key press (hardware keyboard, barcode scanner)
        if (OperatingSystem.IsAndroidVersionAtLeast(26) && MLayout?.GetChildAt(0) is { } surface)
            surface.DefaultFocusHighlightEnabled = false;
        // before Android 16, Back reaches the runtime as a key through SDL
        if (OperatingSystem.IsAndroidVersionAtLeast(36))
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(IOnBackInvokedDispatcher.PriorityDefault, new BackCallback());
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        _runtime?.RefreshSystemTheme();
    }

    // dark icons over a light window and the other way round; before Android 15 the bars have their own dark background
    private void SetDarkBars(bool dark) => RunOnUiThread(() =>
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            const int light = (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars);
            Window?.InsetsController?.SetSystemBarsAppearance(dark ? 0 : light, light);
        }
    });

    private sealed class InsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        private static (int Left, int Top, int Right, int Bottom) _last;

        // they can arrive before the runtime exists
        public static void Apply() => _runtime?.SetSafeInsets(_last.Left, _last.Top, _last.Right, _last.Bottom);

        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var safe = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
                _last = (safe.Left, safe.Top, safe.Right, safe.Bottom);
            }
            // fullscreen: these versions still count the hidden bars, so only the camera's cutout matters
            else if (((SystemUiFlags)(int)v.WindowSystemUiVisibility).HasFlag(SystemUiFlags.HideNavigation))
            {
                _last = default;
                if (OperatingSystem.IsAndroidVersionAtLeast(28) && insets.DisplayCutout is { } cutout)
                    _last = (cutout.SafeInsetLeft, cutout.SafeInsetTop, cutout.SafeInsetRight, cutout.SafeInsetBottom);
            }
            else
            {
                _last = (insets.SystemWindowInsetLeft, insets.SystemWindowInsetTop, insets.SystemWindowInsetRight, insets.SystemWindowInsetBottom);
            }

            Apply();
            return insets;
        }
    }

    [System.Runtime.Versioning.ObsoletedOSPlatform("android33.0")]
    public override void OnBackPressed() => _runtime?.GoBack();

    [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
    private sealed class BackCallback : Java.Lang.Object, IOnBackInvokedCallback
    {
        public void OnBackInvoked() => _runtime?.GoBack();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Main()
    {
        Helio.Controls.Assets.BaseDirectory = _current!.ExtractAssets();
        _runtime = new HelioRuntime();
        _runtime.DarkBarsChanged += _current.SetDarkBars;
        InsetsListener.Apply();
        _runtime.Open(_current.CreateWindow());
        _runtime.Run();
    }

    // files in an APK have no path, so the app's Assets/helio folder is copied to storage, again after each install or update.
    // The copy is replaced as a whole: apps must keep their own data elsewhere.
    private string ExtractAssets()
    {
        string target = Path.Combine(FilesDir!.AbsolutePath, AssetFolder);
        string marker = target + ".version";
        // an update doesn't always change the update time (seen on Android 14), but every install gets its own folder
        string version = $"{PackageManager!.GetPackageInfo(PackageName!, 0)!.LastUpdateTime} {ApplicationInfo!.SourceDir}";
        if (File.Exists(marker) && File.ReadAllText(marker) == version)
            return target;

        if (Directory.Exists(target))
            Directory.Delete(target, true);
        Directory.CreateDirectory(target);
        CopyAssets(AssetFolder, target);
        // last, so an interrupted copy starts over
        File.WriteAllText(marker, version);
        return target;
    }

    private void CopyAssets(string folder, string target)
    {
        foreach (string name in Assets!.List(folder) ?? [])
        {
            string source = $"{folder}/{name}", path = Path.Combine(target, name);
            // files list nothing, and an APK has no empty folders
            if (Assets.List(source) is { Length: > 0 })
            {
                Directory.CreateDirectory(path);
                CopyAssets(source, path);
                continue;
            }

            using var input = Assets.Open(source);
            using var output = File.Create(path);
            input.CopyTo(output);
        }
    }

    // main.c
    [DllImport("main", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe void HelioSetMain(delegate* unmanaged[Cdecl]<void> main);
}
