using Helio.Controls;

namespace Helio.Core;

public class HelioApp
{
    /// <summary>
    /// Opens the window and runs the runtime on the calling thread until every window is closed
    /// </summary>
    public void Run(Window mainWindow)
    {
        var runtime = new HelioRuntime();
        runtime.Open(mainWindow);
        runtime.Run();
    }
}
