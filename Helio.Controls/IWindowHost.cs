namespace Helio.Controls;

/// <summary>
/// What runs open windows (the Helio runtime). Lets a window open and close windows without knowing about SDL.
/// </summary>
public interface IWindowHost
{
    /// <summary>
    /// Opens the window as a native window. May happen after the call returns, on the host's thread.
    /// </summary>
    void Open(Window window);

    void Close(Window window);

    /// <summary>
    /// Monitors connected, for <see cref="Window.Display"/>
    /// </summary>
    int DisplayCount => 1;
}
