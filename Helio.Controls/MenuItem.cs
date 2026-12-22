using System.Drawing;
using System.Numerics;
using System.Text;
using Helio.Rendering;

namespace Helio.Controls;

[LayoutContent(nameof(Items))]
public class MenuItem(string text = "")
{
    /// <summary>
    /// "-" draws a separator. "&amp;File" underlines F and opens with Alt+F, or F while its menu is open; "&amp;&amp;" is a literal &amp;.
    /// </summary>
    public string Text { get; set; } = text;

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Raises <see cref="Click"/> from anywhere in the window and is shown next to the text
    /// </summary>
    public KeyGesture? Shortcut { get; set; }

    /// <summary>
    /// Submenu; when not empty, clicking the item opens it instead of raising <see cref="Click"/>
    /// </summary>
    public List<MenuItem> Items { get; } = [];

    public event EventHandler? Click;

    public bool IsSeparator => Text == "-";

    internal void PerformClick() => Click?.Invoke(this, EventArgs.Empty);

    internal string DisplayText => ParseAccessKey(Text).Text;

    internal Key AccessKey =>
        ParseAccessKey(Text) is (var display, >= 0 and var index) && char.ToUpperInvariant(display[index]) is >= 'A' and <= 'Z' and var letter
            ? Key.A + (letter - 'A')
            : Key.Unknown;

    /// <summary>
    /// The text without its '&amp;' marks and the index of the underlined character, -1 for none
    /// </summary>
    internal static (string Text, int Index) ParseAccessKey(string text)
    {
        if (!text.Contains('&'))
            return (text, -1);

        var builder = new StringBuilder(text.Length);
        int index = -1;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '&' && i + 1 < text.Length)
            {
                i++;
                if (text[i] != '&' && index < 0)
                    index = builder.Length;
            }

            builder.Append(text[i]);
        }

        return (builder.ToString(), index);
    }

    /// <summary>
    /// Draws the display text with its access key underlined
    /// </summary>
    internal void DrawText(IRenderContext ctx, Vector2 position, Color color, int fontSize)
    {
        var (display, index) = ParseAccessKey(Text);
        ctx.DrawText(display, position, color, fontSize);
        if (index < 0)
            return;

        float x = ctx.MeasureText(display[..index], fontSize).X;
        var glyph = ctx.MeasureText(display[index..(index + 1)], fontSize);
        // just under the baseline; line height includes the descent
        ctx.FillRect(position + new Vector2(x, MathF.Round(glyph.Y * 0.82f)), new Vector2(glyph.X, 1), color);
    }

    /// <summary>
    /// The enabled leaf item with this shortcut, searching enabled submenus too
    /// </summary>
    internal static MenuItem? FindShortcut(IEnumerable<MenuItem> items, KeyGesture gesture)
    {
        foreach (var item in items)
        {
            if (!item.Enabled)
                continue;

            if (item.Items.Count == 0 && item.Shortcut == gesture)
                return item;

            if (FindShortcut(item.Items, gesture) is { } found)
                return found;
        }

        return null;
    }
}
