using System.Diagnostics;
using Helio.Controls;

namespace Helio.Diagnostics;

public static class DevTools
{
    /// <summary>
    /// F12 opens or closes a <see cref="DevToolsWindow"/> for the window, and Ctrl+Shift+C selects the control under the mouse.
    /// Calls compile away outside Debug builds.
    /// </summary>
    // shortcut: keys go through PreviewKeyDown, which is skipped under a modal popup; add a window-level hook if that gets in the way
    [Conditional("DEBUG")]
    public static void Attach(Window window)
    {
        DevToolsWindow? tools = null;

        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F12 && e.Modifiers == KeyModifiers.None)
            {
                if (tools is null)
                {
                    tools = new DevToolsWindow(window);
                    tools.Closed += (_, _) => tools = null;
                    window.ShowWindow(tools);
                }
                else
                {
                    tools.Close();
                }

                e.Handled = true;
            }
            else if (tools is not null && e.Key == Key.C && e.Modifiers == (KeyModifiers.Control | KeyModifiers.Shift))
            {
                // the window flags only the deepest control under the mouse
                tools.Select(DevToolsWindow.Descendants(window).FirstOrDefault(x => x.IsHovered) ?? window);
                e.Handled = true;
            }
        };

        window.DrawOverlay += ctx => tools?.DrawHighlight(ctx);
        window.Closed += (_, _) => tools?.Close();
    }
}
