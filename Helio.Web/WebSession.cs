using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Net.WebSockets;
using System.Numerics;
using System.Text.Json;
using Helio.Controls;
using Helio.Rendering;

namespace Helio.Web;

/// <summary>
/// One browser tab: its own UI thread runs the app's windows like <c>HelioRuntime</c> does, stacked in one canvas
/// the way Android's single native window stacks them, and sends each frame as drawing commands
/// </summary>
internal sealed class WebSession(WebSocket socket) : IWindowHost, IClipboard
{
    private sealed class Measurer : ITextMeasurer
    {
        public Vector2 MeasureText(string text, int fontSize) => ServerMetrics.MeasureText(text, fontSize);
    }

    private static readonly Measurer TextMeasurer = new();

    private readonly BlockingCollection<Action> _queue = new();
    private readonly List<Window> _windows = [];
    private readonly Dictionary<Window, (Vector2 Declared, Vector2 Offset)> _placement = [];
    private Vector2 _viewport = new(1024, 768);
    private bool _dark;
    private bool _stopping;
    private string _clipboard = "";

    // frames are coalesced: a slow connection gets the newest one, never a backlog
    private byte[]? _frame;
    private readonly ConcurrentQueue<byte[]> _messages = new();
    private readonly SemaphoreSlim _outgoing = new(0);

    public async Task RunAsync(Func<Window> createWindow, CancellationToken aborted)
    {
        var ui = new Thread(() => Loop(createWindow)) { IsBackground = true, Name = "Helio web session" };
        ui.Start();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        var sender = SendLoop(stop.Token);

        try
        {
            await ReceiveLoop(stop.Token);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
        }

        _queue.Add(() => _stopping = true);
        ui.Join();
        await stop.CancelAsync();
        try { await sender; } catch (OperationCanceledException) { }
    }

    private async Task ReceiveLoop(CancellationToken token)
    {
        var buffer = new ArrayBufferWriter<byte>();
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(buffer.GetMemory(4096), token);
            if (result.MessageType == WebSocketMessageType.Close)
                return;

            buffer.Advance(result.Count);
            if (!result.EndOfMessage)
                continue;

            // the document keeps pointing at its bytes, and the buffer is reused
            var message = JsonDocument.Parse(buffer.WrittenMemory.ToArray());
            buffer.Clear();
            _queue.Add(() =>
            {
                using (message)
                    Handle(message.RootElement);
            });
        }
    }

    private async Task SendLoop(CancellationToken token)
    {
        while (true)
        {
            await _outgoing.WaitAsync(token);
            while (_messages.TryDequeue(out var message))
                await socket.SendAsync(message, WebSocketMessageType.Text, true, token);

            if (Interlocked.Exchange(ref _frame, null) is { } frame)
                await socket.SendAsync(frame, WebSocketMessageType.Text, true, token);

            // the client said goodbye-worthy things already: the app closed its last window
            if (_stopping && _messages.IsEmpty && socket.State == WebSocketState.Open)
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", token);
                return;
            }
        }
    }

    private void Post(byte[] message)
    {
        _messages.Enqueue(message);
        _outgoing.Release();
    }

    private void Loop(Func<Window> createWindow)
    {
        Guard(() => Open(createWindow()));
        var clock = Stopwatch.StartNew();

        while (!_stopping)
        {
            bool busy = _windows.Any(x => x.IsAnimating || x.IsInvalidated);
            bool changed = false;
            if (_queue.TryTake(out var action, busy ? 16 : 500))
            {
                do Guard(action);
                while (!_stopping && _queue.TryTake(out action));
                changed = true;
            }

            float elapsed = (float)clock.Elapsed.TotalSeconds;
            clock.Restart();
            foreach (var window in _windows.ToArray())
                Guard(() => window.Update(elapsed));

            if (!_stopping && _windows.Count > 0 && (changed || _windows.Any(x => x.IsAnimating || x.IsInvalidated)))
                Guard(Render);
        }

        // the tab went away: nobody can answer Closing any more, so windows close without asking
        foreach (var window in _windows.ToArray())
            Guard(() => CloseWindow(window));
    }

    private void Render()
    {
        foreach (var window in _windows)
            window.IsInvalidated = false;

        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            var top = _windows[^1];
            json.WriteStartObject();
            json.WriteString("k", "frame");
            json.WriteString("title", _windows[0].Title);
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

            // windows under the last one that fills the canvas are hidden
            int first = Math.Max(0, _windows.FindLastIndex(x => !x.IsModal));
            for (int i = first; i < _windows.Count; i++)
            {
                var window = _windows[i];
                if (i > 0 && window.IsModal)
                {
                    ctx.Origin(Vector2.Zero);
                    ctx.FillRect(Vector2.Zero, _viewport, Color.FromArgb(110, 0, 0, 0));
                }

                ctx.Origin(_placement[window].Offset);
                window.Draw(ctx);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        Interlocked.Exchange(ref _frame, buffer.WrittenSpan.ToArray());
        _outgoing.Release();
    }

    private void Handle(JsonElement message)
    {
        var top = _windows.LastOrDefault();
        float F(int i) => message[i].GetSingle();
        Vector2 Point() => new Vector2(F(1), F(2)) - (top is null ? Vector2.Zero : _placement[top].Offset);
        KeyModifiers Mods(int i) => (KeyModifiers)message[i].GetInt32();
        MouseButton Button(int i) => message[i].GetInt32() switch { 1 => MouseButton.Middle, 2 => MouseButton.Right, _ => MouseButton.Left };

        switch (message[0].GetString())
        {
            case "r":
                _viewport = Vector2.Max(new Vector2(F(1), F(2)), Vector2.One);
                _dark = message[3].GetBoolean();
                _windows.ForEach(Arrange);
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
            Post(Message("clip", value));
        }
    }

    public void Open(Window window)
    {
        if (_windows.Contains(window))
            return;

        _windows.Add(window);
        _placement[window] = (window.Size, Vector2.Zero);
        Arrange(window);
        window.Host = this;
        window.Clipboard = this;
        window.TextMeasurer = TextMeasurer;
        window.PerformLayout();
        window.OnCreate();
    }

    // shortcut: ignores the window's Display, FullScreen and Scale (the browser zoom scales instead), until kiosk use needs them
    private void Arrange(Window window)
    {
        var declared = _placement[window].Declared;
        window.SystemPrefersDark = _dark;
        window.Size = window.IsModal && window != _windows[0] ? Vector2.Min(declared, _viewport) : _viewport;
        var offset = (_viewport - window.Size) / 2;
        _placement[window] = (declared, new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y)));
    }

    public void Close(Window window)
    {
        if (_windows.Contains(window) && ConfirmTree(window))
            CloseWindow(window);
    }

    // the window and every window it owns, deepest first, must agree; one refusal keeps them all open
    private bool ConfirmTree(Window window)
    {
        foreach (var owned in _windows.Where(x => x.Owner == window).ToArray())
        {
            if (!ConfirmTree(owned))
                return false;
        }

        return window.ConfirmClosing();
    }

    private void CloseWindow(Window window)
    {
        if (!_windows.Contains(window))
            return;

        foreach (var owned in _windows.Where(x => x.Owner == window).ToArray())
            CloseWindow(owned);

        _windows.Remove(window);
        _placement.Remove(window);
        window.OnDestroy();
        window.TextMeasurer = null;
        window.Host = null;
        window.Clipboard = new MemoryClipboard();
        window.RaiseClosed();

        if (_windows.Count == 0 && !_stopping)
        {
            Post(Message("end"));
            _stopping = true;
        }
    }

    private static byte[] Message(string kind, string? text = null)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("k", kind);
            if (text is not null)
                json.WriteString("text", text);
            json.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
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
