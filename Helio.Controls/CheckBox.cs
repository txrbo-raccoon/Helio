using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public class CheckBox : Control
{
    protected override bool IsTabStopByDefault => true;

    private const float TextGap = 6;

    public string Text { get; set; } = "";
    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _boxColor;
    public Color BoxColor { get => _boxColor ?? Styled(nameof(BoxColor), Color.Empty); set => _boxColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }
    private Color? _checkColor;
    public Color CheckColor { get => _checkColor ?? Styled(nameof(CheckColor), Color.Empty); set => _checkColor = value; }

    private bool _checked;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
                return;

            _checked = value;
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? CheckedChanged;

    protected internal override void OnClick() => Checked = !Checked;

    protected internal override void OnKeyDown(Key key)
    {
        if (key == Key.Space)
            OnClick();
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        var textSize = text.MeasureText(Text, FontSize);
        Size = new Vector2(FontSize + TextGap + textSize.X, MathF.Max(FontSize, textSize.Y));
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        var box = new Vector2(FontSize);
        var textSize = ctx.MeasureText(Text, FontSize);

        var boxPos = pos + new Vector2(0, (Size.Y - box.Y) / 2);
        ctx.FillRect(boxPos, box, BoxColor);
        ctx.DrawRect(boxPos, box, BorderColor);

        if (_checked)
            ctx.FillRect(boxPos + new Vector2(3), box - new Vector2(6), CheckColor);

        var textPos = pos + new Vector2(box.X + TextGap, (Size.Y - textSize.Y) / 2);
        ctx.DrawText(Text, textPos, TextColor, FontSize);
    }
}
