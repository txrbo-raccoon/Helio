using Helio.Controls;
using Helio.Rendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Helio.Web;

/// <summary>
/// Serves Helio apps to browsers: the windows run on the server and a canvas client paints them
/// </summary>
public static class HelioWeb
{
    /// <summary>
    /// Maps the client page, its font, images and the WebSocket; each browser tab gets its own session running <paramref name="createWindow"/>'s window
    /// </summary>
    public static WebApplication MapHelio(this WebApplication app, Func<Window> createWindow)
    {
        app.UseWebSockets();

        app.MapGet("/", () =>
        {
            using var page = typeof(HelioWeb).Assembly.GetManifestResourceStream("index.html")!;
            return Results.Text(new StreamReader(page).ReadToEnd(), "text/html; charset=utf-8");
        });

        // the browser draws with the very font the server measures with
        // shortcut: serves the system font file, which may not be licensed for redistribution; ship an open font before going public
        app.MapGet("/helio.ttf", () => Results.File(SdlRenderContext.FontPath, "font/ttf"));

        app.MapGet("/asset", (string p) => ServerMetrics.ImageFile(p) is { } file ? Results.File(file) : Results.NotFound());

        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            // consecutive frames are nearly identical, so deflate with a shared window shrinks one from ~18 KB to ~200 bytes;
            // "dangerous" because size can leak secrets shown next to attacker-chosen text (BREACH), which matters only for such apps
            using var socket = await context.WebSockets.AcceptWebSocketAsync(new WebSocketAcceptContext { DangerousEnableCompression = true });
            // a popup joins the session of the tab that opened it; anything else starts a session
            if (context.Request.Query["s"] is [{ } session] && int.TryParse(context.Request.Query["w"], out int view))
                await WebSession.AttachAsync(session, view, socket, context.RequestAborted);
            else
                await WebSession.RunAsync(socket, createWindow, context.RequestAborted);
        });

        return app;
    }
}
