using Helio.Controls;
using Helio.Core;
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

        app.MapGet("/", () => Results.Text(Resource("index.html"), "text/html; charset=utf-8"));
        app.MapGet("/helio.js", () => Results.Text(Resource("helio.js"), "text/javascript; charset=utf-8"));

        // the browser draws with the very font files the server measures with: the bundled Noto Sans or a window's FontFile
        app.MapGet("/font/{id:int}", (int id) => ServerMetrics.FontFile(id) is { } file ? Results.File(file, "font/ttf") : Results.NotFound());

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

    private static string Resource(string name)
    {
        using var stream = typeof(HelioWeb).Assembly.GetManifestResourceStream(name)!;
        return new StreamReader(stream).ReadToEnd();
    }
}

/// <summary>
/// <see cref="HelioApp"/> on a server: each browser tab gets a window from the app's factory. Helio.Sdk's web target sets it.
/// </summary>
public sealed class WebAppHost : IAppHost
{
    public bool WindowPerSession => true;

    /// <summary>
    /// Serves the app until the server stops; the command line reaches ASP.NET Core (<c>--urls</c> and so on)
    /// </summary>
    public void Run(Func<Window> createWindow)
    {
        var app = WebApplication.CreateSlimBuilder(Environment.GetCommandLineArgs()[1..]).Build();
        app.MapHelio(createWindow);
        app.Run();
    }
}
