using System.Buffers;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Numerics;
using System.Text.Json;
using Helio.Controls;

namespace Helio.Web;

/// <summary>
/// One browser window of a session (the main tab or a popup opened for a Helio window): the windows it shows,
/// the first filling it and modal dialogs centered above, and its socket
/// </summary>
internal sealed class WebView(int id)
{
    public int Id { get; } = id;

    /// <summary>
    /// Null until the popup connects, and again after it went away
    /// </summary>
    public WebSocket? Socket { get; set; }

    public List<Window> Windows { get; } = [];
    public Vector2 Viewport { get; set; } = new(1024, 768);
    public bool Dark { get; set; }

    // frames are coalesced: a slow connection gets the newest one, never a backlog
    private byte[]? _frame;
    private readonly ConcurrentQueue<byte[]> _messages = new();
    private readonly SemaphoreSlim _outgoing = new(0);
    private volatile bool _ended;

    public void Post(byte[] message)
    {
        _messages.Enqueue(message);
        _outgoing.Release();
    }

    public void SetFrame(byte[] frame)
    {
        Interlocked.Exchange(ref _frame, frame);
        _outgoing.Release();
    }

    /// <summary>
    /// Its windows are gone: tells the client, then closes the socket
    /// </summary>
    public void End()
    {
        if (_ended)
            return;

        Post(Message("end"));
        _ended = true;
    }

    /// <summary>
    /// Sends and receives until either side closes; received messages go to <paramref name="handle"/>
    /// </summary>
    public async Task Serve(Action<JsonDocument> handle, CancellationToken aborted)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        var sender = SendLoop(Socket!, stop.Token);
        try
        {
            await ReceiveLoop(Socket!, handle, stop.Token);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
        }

        await stop.CancelAsync();
        try { await sender; } catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
    }

    private static async Task ReceiveLoop(WebSocket socket, Action<JsonDocument> handle, CancellationToken token)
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
            handle(JsonDocument.Parse(buffer.WrittenMemory.ToArray()));
            buffer.Clear();
        }
    }

    private async Task SendLoop(WebSocket socket, CancellationToken token)
    {
        while (true)
        {
            await _outgoing.WaitAsync(token);
            while (_messages.TryDequeue(out var message))
                await socket.SendAsync(message, WebSocketMessageType.Text, true, token);

            if (Interlocked.Exchange(ref _frame, null) is { } frame)
                await socket.SendAsync(frame, WebSocketMessageType.Text, true, token);

            if (_ended && _messages.IsEmpty)
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", token);
                return;
            }
        }
    }

    public static byte[] Message(string kind, Action<Utf8JsonWriter>? body = null)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("k", kind);
            body?.Invoke(json);
            json.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }
}
