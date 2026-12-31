using Helio.Controls;

namespace Helio.Core;

/// <summary>
/// Shows an app's windows somewhere other than the desktop: Helio.Web's server, Helio.Wasm's page
/// </summary>
public interface IAppHost
{
    /// <summary>
    /// True when each user (browser tab) gets windows of its own, so the app must hand over a way to make them
    /// </summary>
    bool WindowPerSession { get; }

    /// <summary>
    /// Shows the windows <paramref name="createWindow"/> makes until the app ends
    /// </summary>
    void Run(Func<Window> createWindow);
}

public class HelioApp
{
    /// <summary>
    /// Where <see cref="Run(Func{Window})"/> shows the app; null is the desktop. Helio.Sdk's web and wasm targets set it before Main.
    /// </summary>
    public static IAppHost? Host { get; set; }

    /// <summary>
    /// Opens the window and runs until every window is closed (on the desktop, on the calling thread)
    /// </summary>
    /// <exception cref="InvalidOperationException">On a host that makes a window per user, such as Helio.Web</exception>
    public void Run(Window mainWindow)
    {
        if (Host is { WindowPerSession: true })
            throw new InvalidOperationException("Each browser tab gets windows of its own here: call Run(() => new MainWindow()) instead");
        Run(() => mainWindow);
    }

    /// <summary>
    /// Runs the app on the current target: one window on the desktop and in WebAssembly, one per browser tab on Helio.Web
    /// </summary>
    public void Run(Func<Window> createWindow)
    {
        if (Host is not null)
        {
            Host.Run(createWindow);
            return;
        }

        var runtime = new HelioRuntime();
        runtime.Open(createWindow());
        runtime.Run();
    }
}
