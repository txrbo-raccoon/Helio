using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Net.WebSockets;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Helio.Controls;
using Helio.Rendering;

namespace Helio.Web;

/// <summary>
/// One user: its own UI thread runs the app's windows like <c>HelioRuntime</c> does. The first window fills the main tab,
/// every other non-modal window gets a browser popup of its own (<see cref="WebView"/>), and modal dialogs are centered
/// over their owner's view. Each frame goes out as drawing commands.
/// </summary>
internal sealed class WebSession : IWindowHost, IClipboard
{
    private sealed class Measurer : ITextMeasurer
    {
        public string FontFile { get; set; } = "";

        public Vector2 MeasureText(string text, int fontSize) => ServerMetrics.MeasureText(FontFile, text, fontSize);
    }

    // stateful (FontFile), so one per session, used only on its UI thread
    private readonly Measurer _measurer = new();
    private static readonly ConcurrentDictionary<string, WebSession> Sessions = new();

    // the popups' key to join this session, so it must not be guessable
    private readonly string _id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    private readonly BlockingCollection<Action> _queue = new();

    // everything below belongs to the UI thread
    private readonly List<WebView> _views = [];
    private readonly Dictionary<Window, (WebView View, Vector2 Declared, Vector2 Offset)> _placement = [];
    private int _nextView;
    private WebView? _input;
    private bool _stopping;
    private string _clipboard = "";

    /// <summary>
    /// A new main tab: starts a session showing <paramref name="createWindow"/>'s window and serves it until the tab goes away
    /// </summary>
    public static async Task RunAsync(WebSocket socket, Func<Window> createWindow, CancellationToken aborted)
    {
        var session = new WebSession();
        var main = new WebView(0) { Socket = socket };
        Sessions[session._id] = session;
        var ui = new Thread(() => session.Loop(() =>
        {
            session._views.Add(main);
            main.Post(WebView.Message("session", json => json.WriteString("id", session._id)));
            session.Open(createWindow());
        })) { IsBackground = true, Name = "Helio web session" };
        ui.Start();

        await main.Serve(message => session.Post(() => session.Handle(main, message)), aborted);

        session.Post(() => session._stopping = true);
        ui.Join();
        Sessions.TryRemove(session._id, out _);
    }

    /// <summary>
    /// A popup the session asked the main tab to open: connects it to its window
    /// </summary>
    public static async Task AttachAsync(string sessionId, int viewId, WebSocket socket, CancellationToken aborted)
    {
        if (!Sessions.TryGetValue(sessionId, out var session))
            return;

        var found = new TaskCompletionSource<WebView?>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Post(() =>
        {
            var view = session._views.Find(x => x.Id == viewId && x.Socket is null);
            if (view is not null)
                view.Socket = socket;
            found.SetResult(view);
        });

        WebView? attached;
        try
        {
            // the session may have ended meanwhile, and then nobody answers
            attached = await found.Task.WaitAsync(TimeSpan.FromSeconds(10), aborted);
        }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException)
        {
            return;
        }

        if (attached is null)
            return;

        await attached.Serve(message => session.Post(() => session.Handle(attached, message)), aborted);
        session.Post(() => session.Detached(attached));
    }

    private void Post(Action action)
    {
        try
        {
            _queue.Add(action);
        }
        catch (InvalidOperationException)
        {
            // the session ended
        }
    }

    private void Loop(Action start)
    {
        Guard(start);
        var clock = Stopwatch.StartNew();

        while (!_stopping)
        {
            bool busy = _placement.Keys.Any(x => x.IsAnimating || x.IsInvalidated);
            bool changed = false;
            if (_queue.TryTake(out var action, busy ? 16 : 500))
            {
                do Guard(action);
                while (!_stopping && _queue.TryTake(out action));
                changed = true;
            }

            float elapsed = (float)clock.Elapsed.TotalSeconds;
            clock.Restart();
            foreach (var window in _placement.Keys.ToArray())
                Guard(() => window.Update(elapsed));

            // shortcut: any change redraws every view, not only the one it was for; track per view if sessions with many popups get slow
            if (!_stopping && (changed || _placement.Keys.Any(x => x.IsAnimating || x.IsInvalidated)))
            {
                foreach (var view in _views.Where(x => x.Socket is not null && x.Windows.Count > 0))
                    Guard(() => Render(view));
            }
        }

        _queue.CompleteAdding();
        // the main tab went away: nobody can answer Closing any more, so windows close without asking, and popups with them
        foreach (var view in _views.ToArray())
            view.End();
        foreach (var window in _placement.Keys.ToArray())
            Guard(() => CloseWindow(window));
    }

    private void Render(WebView view)
    {
        foreach (var window in view.Windows)
            window.IsInvalidated = false;

        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            var top = view.Windows[^1];
            json.WriteStartObject();
            json.WriteString("k", "frame");
            json.WriteString("title", view.Windows[0].Title);
            // the client keeps one history entry per window above the first, so the browser's Back closes them
            json.WriteNumber("n", view.Windows.Count);
            json.WriteString("cursor", top.CurrentCursor switch
            {
                CursorShape.IBeam => "text",
                CursorShape.Hand => "pointer",
                CursorShape.Wait => "wait",
                CursorShape.Crosshair => "crosshair",
                CursorShape.SizeWE => "ew-resize",
                CursorShape.SizeNS => "ns-resize",
                CursorShape.SizeAll => "move",
                CursorShape.No => "not-allowed",
                _ => "default"
            });
            json.WriteStartArray("d");
            var ctx = new CommandContext(json);

            // windows under the last one that fills the view are hidden
            int first = Math.Max(0, view.Windows.FindLastIndex(x => !x.IsModal));
            for (int i = first; i < view.Windows.Count; i++)
            {
                var window = view.Windows[i];
                if (i > 0 && window.IsModal)
                {
                    ctx.Origin(Vector2.Zero);
                    ctx.FillRect(Vector2.Zero, view.Viewport, Color.FromArgb(110, 0, 0, 0));
                }

                ctx.Origin(_placement[window].Offset);
                window.Draw(ctx);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        view.SetFrame(buffer.WrittenSpan.ToArray());
    }

    private void Handle(WebView view, JsonDocument document)
    {
        using (document)
        {
            if (!_views.Contains(view))
                return;

            _input = view;
            try
            {
                Dispatch(view, document.RootElement);
            }
            finally
            {
                _input = null;
            }
        }
    }

    private void Dispatch(WebView view, JsonElement message)
    {
        var top = view.Windows.LastOrDefault();
        float F(int i) => message[i].GetSingle();
        Vector2 Point() => new Vector2(F(1), F(2)) - (top is null ? Vector2.Zero : _placement[top].Offset);
        KeyModifiers Mods(int i) => (KeyModifiers)message[i].GetInt32();
        MouseButton Button(int i) => message[i].GetInt32() switch { 1 => MouseButton.Middle, 2 => MouseButton.Right, _ => MouseButton.Left };

        switch (message[0].GetString())
        {
            case "r":
                view.Viewport = Vector2.Max(new Vector2(F(1), F(2)), Vector2.One);
                view.Dark = message[3].GetBoolean();
                view.Windows.ForEach(Arrange);
                return;

            // the browser blocked the popup: its windows are stacked in this view instead, and Back closes them
            case "inline" when _views.Find(x => x.Id == message[1].GetInt32() && x.Socket is null) is { } blocked:
                MoveWindows(blocked, view);
                return;
        }

        if (top is null)
            return;

        switch (message[0].GetString())
        {
            case "m": top.HandleMouseMove(Point()); break;
            case "d": top.HandleMouseDown(Point(), Button(3), Mods(4)); break;
            case "u": top.HandleMouseUp(Point(), Button(3)); break;
            case "w": top.HandleMouseWheel(new Vector2(F(1), F(2))); break;
            case "td": top.HandleTouchDown(Point()); break;
            case "tm": top.HandleTouchMove(Point()); break;
            case "tu": top.HandleTouchUp(Point()); break;
            case "t": top.HandleTextInput(message[1].GetString() ?? ""); break;
            case "k" when Enum.TryParse(message[1].GetString(), out Key key):
                top.HandleKeyDown(key, Mods(2));
                break;
            // the browser's Back, like Android's: the top popup, else the top window (its Closing can refuse); the first stays
            case "back" when top.HasPopups:
                top.HandleKeyDown(Key.Escape);
                break;
            case "back" when view.Windows.Count > 1:
                Close(top);
                break;
            // the browser only hands over the clipboard in a paste event, so Ctrl+V arrives with its text
            case "p":
                _clipboard = message[1].GetString() ?? "";
                top.HandleKeyDown(Key.V, KeyModifiers.Control);
                break;
        }
    }

    string IClipboard.Text
    {
        get => _clipboard;
        set
        {
            _clipboard = value;
            (_input ?? _views.FirstOrDefault())?.Post(WebView.Message("clip", json => json.WriteString("text", value)));
        }
    }

    public void Open(Window window)
    {
        if (_placement.ContainsKey(window))
            return;

        var opener = _input ?? _views[0];
        WebView view;
        if (_placement.Count == 0)
        {
            view = _views[0];
        }
        else if (window.IsModal)
        {
            view = window.Owner is { } owner && _placement.TryGetValue(owner, out var place) ? place.View : opener;
        }
        else
        {
            // the tab that asked opens the popup; the click that got here still counts as a user gesture, so popup blockers let it through
            view = new WebView(++_nextView) { Viewport = window.Size, Dark = opener.Dark };
            _views.Add(view);
            opener.Post(WebView.Message("open", json =>
            {
                json.WriteNumber("id", view.Id);
                json.WriteNumber("w", window.Size.X);
                json.WriteNumber("h", window.Size.Y);
            }));
        }

        view.Windows.Add(window);
        _placement[window] = (view, window.Size, Vector2.Zero);
        Arrange(window);
        window.Host = this;
        window.Clipboard = this;
        window.TextMeasurer = _measurer;
        window.PerformLayout();
        window.OnCreate();
    }

    // shortcut: ignores the window's Position, Display, FullScreen and Scale (the browser zoom scales instead), until kiosk use needs them
    private void Arrange(Window window)
    {
        var (view, declared, _) = _placement[window];
        window.SystemPrefersDark = view.Dark;
        window.Size = window.IsModal && window != view.Windows[0] ? Vector2.Min(declared, view.Viewport) : view.Viewport;
        var offset = (view.Viewport - window.Size) / 2;
        _placement[window] = (view, declared, new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y)));
    }

    private void MoveWindows(WebView from, WebView to)
    {
        foreach (var window in from.Windows)
        {
            to.Windows.Add(window);
            _placement[window] = _placement[window] with { View = to };
            Arrange(window);
        }

        from.Windows.Clear();
        _views.Remove(from);
        from.End();
    }

    // the user closed a popup window: its window is asked; if it refuses, it comes back inside the main tab so the user sees why
    private void Detached(WebView view)
    {
        view.Socket = null;
        if (!_views.Contains(view) || view.Windows.Count == 0)
            return;

        Close(view.Windows[0]);
        if (_views.Contains(view))
            MoveWindows(view, _views[0]);
    }

    public void Close(Window window)
    {
        if (_placement.ContainsKey(window) && ConfirmTree(window))
            CloseWindow(window);
    }

    // the window and every window it owns, deepest first, must agree; one refusal keeps them all open
    private bool ConfirmTree(Window window)
    {
        foreach (var owned in _placement.Keys.Where(x => x.Owner == window).ToArray())
        {
            if (!ConfirmTree(owned))
                return false;
        }

        return window.ConfirmClosing();
    }

    private void CloseWindow(Window window)
    {
        if (!_placement.Remove(window, out var place))
            return;

        // owned windows go first; Close already asked them
        foreach (var owned in _placement.Keys.Where(x => x.Owner == window).ToArray())
            CloseWindow(owned);

        var view = place.View;
        view.Windows.Remove(window);
        window.OnDestroy();
        window.TextMeasurer = null;
        window.Host = null;
        window.Clipboard = new MemoryClipboard();
        window.RaiseClosed();

        if (view.Windows.Count == 0)
        {
            // a popup closes itself; the main tab says the app ended
            _views.Remove(view);
            view.End();
        }

        if (_placement.Count == 0)
        {
            foreach (var other in _views)
                other.End();
            _stopping = true;
        }
    }

    private static void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            // shortcut: logs and keeps the session alive, an UnhandledException hook when apps need their own reporting
            Console.Error.WriteLine(e);
        }
    }
}
