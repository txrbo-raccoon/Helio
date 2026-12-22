namespace Helio.Controls;

/// <summary>
/// Where relative file paths in layouts (images, stylesheets) start from
/// </summary>
public static class Assets
{
    /// <summary>
    /// Defaults to the app's folder; a designer points it at the open layout's folder
    /// </summary>
    public static string BaseDirectory { get; set; } = AppContext.BaseDirectory;

    /// <summary>
    /// Full path for a layout path, absolute or relative to <see cref="BaseDirectory"/>
    /// </summary>
    public static string Resolve(string path) => Path.GetFullPath(Path.Combine(BaseDirectory, path));
}
