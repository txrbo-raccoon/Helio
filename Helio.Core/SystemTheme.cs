using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace Helio.Core;

/// <summary>
/// Reads the operating system's light/dark preference. SDL2 has no API for it.
/// </summary>
internal static class SystemTheme
{
    private const int CommandTimeoutMs = 1000;

    /// <summary>
    /// Replaces the detection where the setting needs platform APIs (Android)
    /// </summary>
    public static Func<bool>? Detector { get; set; }

    /// <summary>
    /// False when the setting can't be read
    /// </summary>
    // shortcut: GNOME's setting only on Linux (KDE and others read as light); use the freedesktop settings portal over D-Bus for full coverage
    public static bool PrefersDark()
    {
        if (Detector is { } detector)
            return detector();

        try
        {
            if (OperatingSystem.IsWindows())
                return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

            // prints "Dark" in dark mode, fails in light mode
            if (OperatingSystem.IsMacOS())
                return Run("defaults", "read -g AppleInterfaceStyle").Contains("Dark", StringComparison.OrdinalIgnoreCase);

            if (OperatingSystem.IsLinux())
            {
                return Run("gsettings", "get org.gnome.desktop.interface color-scheme").Contains("prefer-dark", StringComparison.Ordinal)
                       || Run("gsettings", "get org.gnome.desktop.interface gtk-theme").Contains("dark", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // missing tool or no permission: treat as light
        }

        return false;
    }

    private static string Run(string command, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(command, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        });

        if (process is null)
            return "";

        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(CommandTimeoutMs))
        {
            process.Kill();
            return "";
        }

        return output.Result;
    }
}
