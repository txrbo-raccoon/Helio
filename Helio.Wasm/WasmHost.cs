using System.Numerics;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Helio.Controls;
using Helio.Rendering;
using Helio.Web;

namespace Helio.Wasm;

/// <summary>
/// Runs Helio apps in the browser on WebAssembly. The page loads <c>_content/Helio.Wasm/helio-wasm.js</c>, which starts .NET.
/// </summary>
public static class HelioWasm
{
    /// <summary>
    /// Shows the window filling the page; call it from Main, which may then return. Windows it opens are stacked above it,
    /// modal ones centered, and the browser's Back closes the top one.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">Outside a browser</exception>
    public static void Run(Window window)
    {
        if (!OperatingSystem.IsBrowser())
            throw new PlatformNotSupportedException("Helio.Wasm runs in a browser; publish the app as WebAssembly");
        WasmHost.Instance.Open(window);
    }

    private static bool _filesWritten;

    /// <summary>
    /// Writes the files Helio.Sdk embedded in the app (its CopyToOutputDirectory files: stylesheets, strings, data) into
    /// WebAssembly's in-memory file system under <see cref="Assets.BaseDirectory"/>, so the app reads them with File as on the desktop
    /// </summary>
    // shortcut: never written back, so what the app saves is lost on reload; localStorage when an app needs to keep data
    public static void WriteAppFiles()
    {
        if (_filesWritten || System.Reflection.Assembly.GetEntryAssembly() is not { } app)
            return;

        _filesWritten = true;
        foreach (var name in app.GetManifestResourceNames().Where(x => x.StartsWith("helio-files/", StringComparison.Ordinal)))
        {
            var path = Assets.Resolve(name["helio-files/".Length..]);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var resource = app.GetManifestResourceStream(name)!;
            using var file = File.Create(path);
            resource.CopyTo(file);
        }
    }
}

/// <summary>
/// <see cref="Helio.Core.HelioApp"/> in the browser: the app's files go into the in-memory file system before its window is made.
/// Helio.Sdk's wasm target sets it.
/// </summary>
public sealed class WasmAppHost : Helio.Core.IAppHost
{
    public bool WindowPerSession => false;

    public void Run(Func<Window> createWindow)
    {
        HelioWasm.WriteAppFiles();
        HelioWasm.Run(createWindow());
    }
}

/// <summary>
/// The page's windows on the browser's only thread: helio-wasm.js calls <see cref="Tick"/> from requestAnimationFrame
/// while something changed or moves, and <see cref="Input"/> for every input message
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed partial class WasmHost : IWindowHost, IClipboard
{
    public static readonly WasmHost Instance = new();

    private readonly List<Window> _windows = [];
    private readonly Dictionary<Window, (Vector2 Declared, Vector2 Offset)> _placement = [];
    private readonly WasmMetrics _metrics = new();
    private Vector2 _viewport = new(1024, 768);
    private bool _dark;
    private bool _changed = true;
    private string _clipboard = "";

    public void Open(Window window)
    {
        if (_placement.ContainsKey(window))
            return;

        _windows.Add(window);
        _placement[window] = (window.Size, Vector2.Zero);
        Arrange(window);
        window.Host = this;
        window.Clipboard = this;
        window.TextMeasurer = _metrics;
        window.PerformLayout();
        window.OnCreate();
        Changed();
    }

    public void Close(Window window)
    {
        if (_placement.ContainsKey(window) && Canvas.ConfirmClosing(window, _windows))
            CloseWindow(window);
    }

    private void CloseWindow(Window window)
    {
        if (!_placement.Remove(window))
            return;

        // owned windows go first; Close already asked them
        foreach (var owned in _windows.Where(x => x.Owner == window).ToArray())
            CloseWindow(owned);

        _windows.Remove(window);
        window.OnDestroy();
        window.TextMeasurer = null;
        window.Host = null;
        window.Clipboard = new MemoryClipboard();
        window.RaiseClosed();
        Changed();
        if (_windows.Count == 0)
            Js.End();
    }

    // shortcut: ignores the window's Position, Display, FullScreen and Scale (the browser zoom scales instead), like Helio.Web
    private void Arrange(Window window)
    {
        var (declared, _) = _placement[window];
        window.SystemPrefersDark = _dark;
        window.Size = window.IsModal && window != _windows[0] ? Vector2.Min(declared, _viewport) : _viewport;
        var offset = (_viewport - window.Size) / 2;
        _placement[window] = (declared, new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y)));
    }

    private void Changed()
    {
        _changed = true;
        Js.Schedule();
    }

    private void Handle(JsonElement message)
    {
        _changed = true;
        if (message[0].GetString() == "r")
        {
            _viewport = Vector2.Max(new Vector2(message[1].GetSingle(), message[2].GetSingle()), Vector2.One);
            _dark = message[3].GetBoolean();
            _windows.ForEach(Arrange);
            return;
        }

        if (_windows.LastOrDefault() is not { } top || Canvas.Input(top, _placement[top].Offset, message))
            return;

        switch (message[0].GetString())
        {
            // the browser's Back: the top popup, else the top window (its Closing can refuse); the first stays
            case "back" when top.HasPopups:
                top.HandleKeyDown(Key.Escape);
                break;
            case "back" when _windows.Count > 1:
                Close(top);
                break;
            // the browser only hands over the clipboard in a paste event, so Ctrl+V arrives with its text
            case "p":
                _clipboard = message[1].GetString() ?? "";
                top.HandleKeyDown(Key.V, KeyModifiers.Control);
                break;
        }
    }

    private bool Busy => _windows.Any(x => x.IsAnimating || x.IsInvalidated);

    string IClipboard.Text
    {
        get => _clipboard;
        set
        {
            _clipboard = value;
            Js.Copy(value);
        }
    }

    [JSExport]
    internal static void Input(string json) => Guard(() =>
    {
        using var message = JsonDocument.Parse(json);
        Instance.Handle(message.RootElement);
    });

    /// <summary>
    /// Advances animations and paints if anything changed; true while another frame is needed
    /// </summary>
    [JSExport]
    internal static bool Tick(double seconds)
    {
        var host = Instance;
        foreach (var window in host._windows.ToArray())
            Guard(() => window.Update((float)seconds));

        if (host._windows.Count > 0 && (host._changed || host.Busy))
        {
            host._changed = false;
            Guard(() => Js.Frame(Encoding.UTF8.GetString(Canvas.Frame(host._windows, x => host._placement[x].Offset, host._viewport, host._metrics))));
        }

        return host.Busy;
    }

    /// <summary>
    /// An image or font arrived: sizes measured before it are wrong, so everything is measured and painted again
    /// </summary>
    [JSExport]
    internal static void Loaded()
    {
        Instance._metrics.Clear();
        Instance._changed = true;
    }

    private static void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            // shortcut: logs to the browser console and keeps the app alive, an UnhandledException hook when apps need their own reporting
            Console.Error.WriteLine(e);
        }
    }
}

/// <summary>
/// helio-wasm.js functions
/// </summary>
[SupportedOSPlatform("browser")]
internal static partial class Js
{
    [JSImport("frame", "helio")]
    public static partial void Frame(string json);

    [JSImport("schedule", "helio")]
    public static partial void Schedule();

    [JSImport("copy", "helio")]
    public static partial void Copy(string text);

    [JSImport("end", "helio")]
    public static partial void End();

    [JSImport("measure", "helio")]
    public static partial double Measure(int font, int size, string text);

    /// <summary>
    /// Ascent and descent in pixels
    /// </summary>
    [JSImport("lineMetrics", "helio")]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static partial double[] LineMetrics(int font, int size);

    /// <summary>
    /// Width and height, or empty while the image loads or when it can't
    /// </summary>
    [JSImport("imageSize", "helio")]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static partial double[] ImageSize(string path);

    /// <summary>
    /// Registers a font file and returns its id
    /// </summary>
    [JSImport("addFont", "helio")]
    public static partial int AddFont(string path);
}

/// <summary>
/// Text and image sizes from the browser's canvas, so layout matches what it draws
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WasmMetrics : ITextMeasurer, ICanvasMetrics
{
    // font files by the id the client loads them with; "" is the bundled Noto Sans, id 0
    private readonly Dictionary<string, int> _fonts = new() { [""] = 0 };
    private readonly Dictionary<(int Font, string Text, int Size), float> _widths = [];
    private readonly Dictionary<(int Font, int Size), (int Ascent, int Height)> _lines = [];

    public string FontFile { get; set; } = "";

    public void Clear()
    {
        _widths.Clear();
        _lines.Clear();
    }

    // shortcut: a font file that fails to load draws and measures with the browser's fallback font, not the bundled one
    private int Font(string file)
    {
        if (!_fonts.TryGetValue(file, out int id))
            _fonts[file] = id = Js.AddFont(file);
        return id;
    }

    private (int Ascent, int Height) Line(int font, int size)
    {
        if (!_lines.TryGetValue((font, size), out var line))
        {
            var m = Js.LineMetrics(font, size);
            _lines[(font, size)] = line = ((int)Math.Ceiling(m[0]), (int)Math.Ceiling(m[0]) + (int)Math.Ceiling(m[1]));
        }

        return line;
    }

    public Vector2 MeasureText(string font, string text, int size)
    {
        int id = Font(font);
        if (!_widths.TryGetValue((id, text, size), out float width))
        {
            // shortcut: clears the whole cache when it grows, an LRU if apps show much varied text
            if (_widths.Count > 20000)
                _widths.Clear();
            _widths[(id, text, size)] = width = text.Length == 0 ? 0 : (float)Js.Measure(id, size, text);
        }

        return new Vector2(width, Line(id, size).Height);
    }

    public Vector2 MeasureText(string text, int fontSize) => MeasureText(FontFile, text, fontSize);

    public (int Ascent, int FontId) TextInfo(string font, int size)
    {
        int id = Font(font);
        return (Line(id, size).Ascent, id);
    }

    public Vector2? ImageSize(string path) => Js.ImageSize(path) is [var w, var h] ? new Vector2((float)w, (float)h) : null;
}
