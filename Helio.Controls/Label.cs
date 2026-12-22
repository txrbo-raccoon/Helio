using System.Drawing;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Text; '\n' breaks lines. It sizes itself to the text unless <see cref="AutoSize"/> is off, which lets
/// <see cref="TextAlign"/> place the lines inside a fixed width (right-aligned totals, for example).
/// </summary>
public class Label : Control
{
    public string Text { get; set; } = "";
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }

    public bool AutoSize { get; set; } = true;
    public TextAlign TextAlign { get; set; }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        if (AutoSize)
            Size = TextBlock.Measure(text, Text, FontSize);
    }

    protected internal override void OnDraw(IRenderContext ctx) =>
        TextBlock.Draw(ctx, Text, AbsolutePosition, Size.X, FontSize, TextColor, TextAlign);
}
