using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Helio.Controls;
using Helio.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Helio.Tests;

/// <summary>
/// Helio.Web through a real Kestrel server and WebSocket, as index.html talks to it
/// </summary>
public class WebTests
{
    private sealed class Client(ClientWebSocket socket) : IAsyncDisposable
    {
        public static async Task<Client> Connect(Uri server, string query = "")
        {
            var socket = new ClientWebSocket();
            await socket.ConnectAsync(new Uri($"ws://{server.Authority}/ws{query}"), Timeout());
            return new Client(socket);
        }

        public Task Send(params object[] message) =>
            socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message), WebSocketMessageType.Text, true, Timeout());

        /// <summary>
        /// The next message of that kind matching the condition; others are skipped
        /// </summary>
        public async Task<JsonElement> Next(string kind, Func<JsonElement, bool>? where = null)
        {
            var buffer = new byte[1 << 20];
            var token = Timeout();
            while (true)
            {
                int count = 0;
                ValueWebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer.AsMemory(count), token);
                    count += result.Count;
                } while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Close)
                    throw new InvalidOperationException("server closed the socket");

                var message = JsonDocument.Parse(buffer.AsMemory(0, count)).RootElement.Clone();
                if (message.GetProperty("k").GetString() == kind && (where is null || where(message)))
                    return message;
            }
        }

        public ValueTask DisposeAsync()
        {
            socket.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private static CancellationToken Timeout() => new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token;

    private static IEnumerable<JsonElement> Commands(JsonElement frame, string op) =>
        frame.GetProperty("d").EnumerateArray().Where(x => x[0].GetString() == op);

    private static bool Shows(JsonElement frame, string text) => Commands(frame, "t").Any(x => x[1].GetString() == text);

    private static async Task<(WebApplication App, Uri Server)> Serve(Func<Window> createWindow)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.MapHelio(createWindow);
        await app.StartAsync();
        return (app, new Uri(app.Urls.First()));
    }

    [Fact]
    public async Task MainTab_DrawsTheWindow_AndClicksReachIt()
    {
        var clicked = new TaskCompletionSource();
        var (app, server) = await Serve(() =>
        {
            var window = new Window { Title = "Web test", Size = new(400, 300) };
            var button = new Button { Text = "Hola", Position = new(10, 10), Size = new(100, 30) };
            button.Click += (_, _) => clicked.TrySetResult();
            window.Add(button);
            return window;
        });
        await using (app)
        await using (var tab = await Client.Connect(server))
        {
            await tab.Send("r", 400, 300, false);
            var frame = await tab.Next("frame", x => Shows(x, "Hola"));
            Assert.Equal("Web test", frame.GetProperty("title").GetString());

            await tab.Send("d", 20, 20, 0, 0);
            await tab.Send("u", 20, 20, 0);
            await clicked.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact]
    public async Task SecondWindow_OpensInAPopup_AndComesBackWhenItRefusesToClose()
    {
        var (app, server) = await Serve(() =>
        {
            var main = new Window { Size = new(400, 300) };
            var open = new Button { Text = "Open", Position = new(10, 10), Size = new(100, 30) };
            open.Click += (_, _) =>
            {
                var editor = new Window { Size = new(200, 150) };
                editor.Add(new Label { Text = "Editor" });
                editor.Closing += (_, e) => e.Cancel = true;
                main.ShowWindow(editor);
            };
            main.Add(open);
            return main;
        });
        await using (app)
        await using (var tab = await Client.Connect(server))
        {
            var session = (await tab.Next("session")).GetProperty("id").GetString();
            await tab.Send("r", 400, 300, false);
            await tab.Next("frame", x => Shows(x, "Open"));

            await tab.Send("d", 20, 20, 0, 0);
            await tab.Send("u", 20, 20, 0);
            var opened = await tab.Next("open");
            Assert.Equal(200, opened.GetProperty("w").GetSingle());

            var popup = await Client.Connect(server, $"?s={session}&w={opened.GetProperty("id").GetInt32()}");
            await popup.Send("r", 200, 150, false);
            await popup.Next("frame", x => Shows(x, "Editor"));

            // the user closes the popup; Closing refuses, so the editor is stacked in the main tab instead
            await popup.DisposeAsync();
            var frame = await tab.Next("frame", x => Shows(x, "Editor"));
            Assert.Equal(2, frame.GetProperty("n").GetInt32());
        }
    }

    [Fact]
    public async Task Fonts_BundledByDefault_WindowFontServedById_AndUnknownFilesRefused()
    {
        var font = Path.Combine(Path.GetTempPath(), $"helio-web-test-{Guid.NewGuid():N}.ttf");
        using (var bundled = typeof(HelioWeb).Assembly.GetManifestResourceStream("helio.ttf")!)
        using (var copy = File.Create(font))
            bundled.CopyTo(copy);

        var (app, server) = await Serve(() =>
        {
            var window = new Window { Size = new(400, 300), FontFile = font };
            window.Add(new Label { Text = "Fuente" });
            return window;
        });
        try
        {
            await using (app)
            await using (var tab = await Client.Connect(server))
            {
                await tab.Send("r", 400, 300, false);
                var frame = await tab.Next("frame", x => Shows(x, "Fuente"));
                int id = Commands(frame, "F").Single()[1].GetInt32();
                Assert.True(id > 0);

                using var http = new HttpClient { BaseAddress = server };
                Assert.Equal(new FileInfo(font).Length, (await http.GetByteArrayAsync($"font/{id}")).Length);
                Assert.True((await http.GetByteArrayAsync("font/0")).Length > 100_000);
                Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("font/9999")).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("asset?p=" + Uri.EscapeDataString(font))).StatusCode);
            }
        }
        finally
        {
            File.Delete(font);
        }
    }

    [Fact]
    public async Task UnreadableWindowFont_FallsBackToTheBundledOne()
    {
        var (app, server) = await Serve(() =>
        {
            var window = new Window { Size = new(400, 300), FontFile = "missing-font.ttf" };
            window.Add(new Label { Text = "Fallback" });
            return window;
        });
        await using (app)
        await using (var tab = await Client.Connect(server))
        {
            await tab.Send("r", 400, 300, false);
            var frame = await tab.Next("frame", x => Shows(x, "Fallback"));
            Assert.Empty(Commands(frame, "F"));
        }
    }
}
