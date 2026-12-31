namespace Helio.Core;

/// <summary>
/// <see cref="HelioApp"/> on Android, where the system starts the activity instead of Main: the activity Helio.Sdk generates
/// runs Main once, and <see cref="HelioApp.Run(Func{Helio.Controls.Window})"/> hands its window factory over here.
/// Helio.Sdk's android target sets it.
/// </summary>
public sealed class AndroidAppHost : IAppHost
{
    // the process outlives activities (rotation is handled, but the system can recreate one), and Main runs only once
    private static Func<Helio.Controls.Window>? _createWindow;

    public bool WindowPerSession => false;

    public void Run(Func<Helio.Controls.Window> createWindow) => _createWindow = createWindow;

    /// <summary>
    /// The app's main window: runs <paramref name="main"/> first if it hasn't run yet
    /// </summary>
    /// <exception cref="InvalidOperationException">When Main didn't call HelioApp.Run</exception>
    public static Helio.Controls.Window CreateWindow(Action main)
    {
        if (_createWindow is null)
            main();
        return _createWindow?.Invoke() ?? throw new InvalidOperationException("The app's Main must call new HelioApp().Run(...)");
    }
}
