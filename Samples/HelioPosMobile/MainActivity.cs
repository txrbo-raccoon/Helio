using System.Globalization;
using Android.App;
using Android.Content.PM;
using Helio.Core;

// SDL sets the orientation itself, from this hint
[assembly: MetaData("SDL_ENV.SDL_IOS_ORIENTATIONS", Value = "LandscapeLeft LandscapeRight")]

namespace HelioPos;

[Activity(MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleInstance, Theme = "@android:style/Theme.DeviceDefault.NoActionBar",
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.LayoutDirection | ConfigChanges.Locale | ConfigChanges.Orientation | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard
        | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public class MainActivity : HelioActivity
{
    protected override Helio.Controls.Window CreateWindow()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");

        var screen = Resources!.DisplayMetrics!;
        // laid out for a 1024x700 monitor: a phone shows it smaller instead of cutting it
        float scale = Math.Min(screen.Density, Math.Min(Math.Max(screen.WidthPixels, screen.HeightPixels) / 1024f, Math.Min(screen.WidthPixels, screen.HeightPixels) / 700f));
        return new SalesWindow(Catalog.Open(Path.Combine(FilesDir!.AbsolutePath, "catalog.json"))) { FullScreen = true, Scale = scale };
    }
}
