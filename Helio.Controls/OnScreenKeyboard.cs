using System.Drawing;
using System.Globalization;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum KeyboardKind
{
    /// <summary>
    /// Letters, digits and punctuation
    /// </summary>
    Text,

    /// <summary>
    /// Digits, sign and the culture's decimal separator
    /// </summary>
    Number,

    /// <summary>
    /// No on-screen keyboard
    /// </summary>
    None
}

/// <summary>
/// Touch keyboard that types into the window's focused control without taking the focus itself.
/// A window in <see cref="Window.TouchMode"/> shows one as a popup next to the focused text box;
/// placed in a layout, it is a fixed keypad (a POS numeric pad, for example).
/// </summary>
// shortcut: one Spanish-friendly QWERTY layout with ñ, no key repeat, no accents; add layouts when other markets need them
public class OnScreenKeyboard : Control
{
    private const float Gap = 4;

    private enum Action
    {
        Text,
        Backspace,
        Enter,
        Shift,
        Hide
    }

    private readonly record struct KeyCap(string Label, Action Action, float Width = 1);

    public KeyboardKind Layout { get; set; }
    public float KeyHeight { get; set; } = 48;

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 18); set => _fontSize = value; }
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _keyColor;
    public Color KeyColor { get => _keyColor ?? Styled(nameof(KeyColor), Color.Empty); set => _keyColor = value; }
    private Color? _highlightColor;
    public Color HighlightColor { get => _highlightColor ?? Styled(nameof(HighlightColor), Color.Empty); set => _highlightColor = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    private bool _shift;
    private (int Row, int Key)? _pressed;

    protected internal override bool FocusOnClick => false;
    protected internal override bool? PansOnTouch => false;

    // the popup a window shows can hide itself; a keypad in a layout can't
    private bool IsPopup => Parent is PopupLayer;

    /// <summary>
    /// Size that fits the layout's keys: the text layout up to 720 wide, the number pad 260
    /// </summary>
    public Vector2 PreferredSize(float maxWidth)
    {
        int rows = Rows().Count;
        float width = Layout == KeyboardKind.Number ? 260 : MathF.Min(maxWidth, 720);
        return new Vector2(width, Gap + rows * (KeyHeight + Gap));
    }

    private string DecimalSeparator =>
        ((Root as Window)?.Focused is NumericUpDown number ? number.CultureInfo : CultureInfo.CurrentCulture).NumberFormat.NumberDecimalSeparator;

    private List<KeyCap[]> Rows()
    {
        var hide = new KeyCap("", Action.Hide, IsPopup ? 1.5f : 0);
        if (Layout == KeyboardKind.Number)
        {
            return
            [
                [Char("7"), Char("8"), Char("9"), new("", Action.Backspace)],
                [Char("4"), Char("5"), Char("6"), Char("-")],
                [Char("1"), Char("2"), Char("3"), IsPopup ? hide with { Width = 1 } : Char("+")],
                [Char("0"), Char(DecimalSeparator), new("", Action.Enter, 2)]
            ];
        }

        return
        [
            Chars("1234567890"),
            Chars("qwertyuiop"),
            Chars("asdfghjklñ"),
            [new("", Action.Shift, 1.5f), .. Chars("zxcvbnm"), new("", Action.Backspace, 1.5f)],
            [hide, Char(","), new(" ", Action.Text, IsPopup ? 5 : 6.5f), Char("."), new("", Action.Enter, 1.5f)]
        ];

        static KeyCap Char(string text) => new(text, Action.Text);
        static KeyCap[] Chars(string text) => text.Select(c => Char(c.ToString())).ToArray();
    }

    // key rectangles in window coordinates; every row spans the width the widest row needs
    private IEnumerable<(int Row, int Key, KeyCap Cap, Vector2 Position, Vector2 Size)> Keys()
    {
        var rows = Rows();
        float units = rows.Max(row => row.Sum(cap => cap.Width));
        float unit = (Size.X - Gap) / units;
        var origin = AbsolutePosition;

        for (int r = 0; r < rows.Count; r++)
        {
            float x = Gap;
            for (int k = 0; k < rows[r].Length; k++)
            {
                var cap = rows[r][k];
                if (cap.Width > 0)
                    yield return (r, k, cap, origin + new Vector2(x, Gap + r * (KeyHeight + Gap)), new Vector2(cap.Width * unit - Gap, KeyHeight));
                x += cap.Width * unit;
            }
        }
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, BackgroundColor);

        foreach (var (row, key, cap, keyPos, keySize) in Keys())
        {
            bool lit = _pressed == (row, key) || (cap.Action == Action.Shift && _shift);
            ctx.FillRect(keyPos, keySize, lit ? HighlightColor : KeyColor);
            ctx.DrawRect(keyPos, keySize, BorderColor);

            if (cap.Action == Action.Text)
            {
                var label = Label(cap);
                var measured = ctx.MeasureText(label, FontSize);
                ctx.DrawText(label, keyPos + (keySize - measured) / 2, TextColor, FontSize);
            }
            else
            {
                DrawIcon(ctx, cap.Action, keyPos + keySize / 2, TextColor);
            }
        }

        ctx.DrawRect(pos, Size, BorderColor);
    }

    // drawn instead of arrow characters, which many fonts (Segoe UI among them) lack
    private void DrawIcon(IRenderContext ctx, Action action, Vector2 center, Color color)
    {
        float s = MathF.Round(KeyHeight / 6);
        switch (action)
        {
            case Action.Backspace:
                Triangle(ctx, center - new Vector2(s, 0), Vector2.UnitX, s, color);
                ctx.FillRect(center + new Vector2(-s, -1), new Vector2(2 * s, 3), color);
                break;
            case Action.Shift:
                Triangle(ctx, center - new Vector2(0, s), Vector2.UnitY, s, color);
                ctx.FillRect(center + new Vector2(-1, -s), new Vector2(3, 2 * s), color);
                break;
            case Action.Enter:
                ctx.FillRect(center + new Vector2(s, -s), new Vector2(3, s + 2), color);
                ctx.FillRect(center + new Vector2(-s, -1), new Vector2(2 * s + 3, 3), color);
                Triangle(ctx, center - new Vector2(s + s / 2, 0), Vector2.UnitX, s / 1.5f, color);
                break;
            case Action.Hide:
                Triangle(ctx, center + new Vector2(0, s / 2), -Vector2.UnitY, s, color);
                ctx.FillRect(center + new Vector2(-s, s / 2 + 3), new Vector2(2 * s + 1, 2), color);
                break;
        }
    }

    // filled triangle with its tip at the point, opening along the direction (a unit axis), built from 1-unit strips
    private static void Triangle(IRenderContext ctx, Vector2 tip, Vector2 direction, float size, Color color)
    {
        for (int i = 0; i < size; i++)
        {
            var strip = tip + direction * i;
            if (direction.X != 0)
                ctx.FillRect(new Vector2(strip.X, strip.Y - i), new Vector2(1, 2 * i + 1), color);
            else
                ctx.FillRect(new Vector2(strip.X - i, strip.Y), new Vector2(2 * i + 1, 1), color);
        }
    }

    private string Label(KeyCap cap) => cap.Action == Action.Text && _shift ? cap.Label.ToUpper(CultureInfo.CurrentCulture) : cap.Label;

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button != MouseButton.Left || Root is not Window window)
            return;

        foreach (var (row, key, cap, keyPos, keySize) in Keys())
        {
            if (position.X < keyPos.X || position.Y < keyPos.Y || position.X >= keyPos.X + keySize.X || position.Y >= keyPos.Y + keySize.Y)
                continue;

            _pressed = (row, key);
            Press(window, cap);
            return;
        }
    }

    protected internal override void OnMouseUp(Vector2 position, MouseButton button) => _pressed = null;

    private void Press(Window window, KeyCap cap)
    {
        switch (cap.Action)
        {
            case Action.Text:
                window.HandleTextInput(Label(cap));
                _shift = false;
                break;
            case Action.Backspace:
                window.HandleKeyDown(Key.Backspace);
                break;
            case Action.Enter:
                window.HandleKeyDown(Key.Enter);
                break;
            case Action.Shift:
                _shift = !_shift;
                break;
            case Action.Hide:
                window.DismissKeyboard();
                break;
        }
    }
}
