using Android.App;
using Android.Content.PM;
using Helio.Core;

namespace HelioMobile;

// SDL handles these changes itself; without them Android would restart the activity on every rotation
[Activity(MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleInstance, Theme = "@android:style/Theme.DeviceDefault.NoActionBar",
    ConfigurationChanges = ConfigChanges.LayoutDirection | ConfigChanges.Locale | ConfigChanges.Orientation | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard
        | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public class MainActivity : HelioActivity
{
    protected override Helio.Controls.Window CreateWindow() => new MainWindow();
}
