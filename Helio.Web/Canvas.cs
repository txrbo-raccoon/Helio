using System.Buffers;
using System.Drawing;
using System.Numerics;
using System.Text.Json;
using Helio.Controls;

namespace Helio.Web;

/// <summary>
/// Text and image metrics for <see cref="CommandContext"/>: SDL2_ttf/SDL2_image on the server, the browser's canvas in Helio.Wasm
/// </summary>
internal interface ICanvasMetrics
{
    Vector2 MeasureText(string font, string text, int size);

    /// <summary>
    /// Pixels from the line top to the baseline, and the id the client loads the font with (0 is the bundled one)
    /// </summary>
    (int Ascent, int FontId) TextInfo(string font, int size);

    Vector2? ImageSize(string path);
}

/// <summary>
/// What Helio.Web and Helio.Wasm share (this file is linked into both): a frame of stacked windows as drawing commands
/// for helio.js, and helio.js input messages turned into Window.Handle* calls
/// </summary>
internal static class Canvas
{
    /// <summary>
    /// The frame message for one browser view: <paramref name="windows"/> bottom to top, each at its offset.
    /// Windows under the last one that fills the view are hidden; modal ones dim what is below.
    /// </summary>
    public static byte[] Frame(IReadOnlyList<Window> windows, Func<Window, Vector2> offset, Vector2 viewport, ICanvasMetrics metrics)
    {
        foreach (var window in windows)
            window.IsInvalidated = false;

        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            var top = windows[^1];
            json.WriteStartObject();
            json.WriteString("k", "frame");
            json.WriteString("title", windows[0].Title);
            // the client keeps one history entry per window above the first, so the browser's Back closes them
            json.WriteNumber("n", windows.Count);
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
            var ctx = new CommandContext(json, metrics);

            int first = 0;
            for (int i = windows.Count - 1; i > 0; i--)
            {
                if (!windows[i].IsModal)
                {
                    first = i;
                    break;
                }
            }

            for (int i = first; i < windows.Count; i++)
            {
                var window = windows[i];
                if (i > 0 && window.IsModal)
                {
                    ctx.Origin(Vector2.Zero);
                    ctx.FillRect(Vector2.Zero, viewport, Color.FromArgb(110, 0, 0, 0));
                }

                ctx.Origin(offset(window));
                window.Draw(ctx);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// Pointer, wheel, touch and key messages for the top window at <paramref name="offset"/>; false for any other message
    /// </summary>
    public static bool Input(Window top, Vector2 offset, JsonElement message)
    {
        float F(int i) => message[i].GetSingle();
        Vector2 Point() => new Vector2(F(1), F(2)) - offset;
        KeyModifiers Mods(int i) => (KeyModifiers)message[i].GetInt32();
        MouseButton Button(int i) => message[i].GetInt32() switch { 1 => MouseButton.Middle, 2 => MouseButton.Right, _ => MouseButton.Left };

        switch (message[0].GetString())
        {
            case "m": top.HandleMouseMove(Point()); return true;
            case "d": top.HandleMouseDown(Point(), Button(3), Mods(4)); return true;
            case "u": top.HandleMouseUp(Point(), Button(3)); return true;
            case "w": top.HandleMouseWheel(new Vector2(F(1), F(2))); return true;
            case "td": top.HandleTouchDown(Point()); return true;
            case "tm": top.HandleTouchMove(Point()); return true;
            case "tu": top.HandleTouchUp(Point()); return true;
            case "t": top.HandleTextInput(message[1].GetString() ?? ""); return true;
            case "k":
                if (Enum.TryParse(message[1].GetString(), out Key key))
                    top.HandleKeyDown(key, Mods(2));
                return true;
            default: return false;
        }
    }

    /// <summary>
    /// Asks the window and every open window it owns, deepest first; one refusal keeps them all open
    /// </summary>
    public static bool ConfirmClosing(Window window, IEnumerable<Window> open)
    {
        foreach (var owned in open.Where(x => x.Owner == window).ToArray())
        {
            if (!ConfirmClosing(owned, open))
                return false;
        }

        return window.ConfirmClosing();
    }
}
