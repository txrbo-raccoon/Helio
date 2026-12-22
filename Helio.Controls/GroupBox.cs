using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Panel framed by a border with a caption in its top edge. Children keep the panel's coordinates, so leave room for the caption.
/// </summary>
public class GroupBox : Panel
{
    private const float CaptionInset = 8;
    private const float CaptionGap = 4;

    public string Text { get; set; } = "";

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    private float _captionHeight;

    // docked children stay inside the frame, below the caption
    protected internal override (Vector2 Position, Vector2 Size) DockArea =>
        (new Vector2(1, _captionHeight), Vector2.Max(ClientSize - new Vector2(2, _captionHeight + 1), Vector2.Zero));

    protected internal override void OnLayout(ITextMeasurer text)
    {
        _captionHeight = text.MeasureText(Text, FontSize).Y;
        base.OnLayout(text);
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);

        var pos = AbsolutePosition;
        var caption = ctx.MeasureText(Text, FontSize);
        float top = MathF.Round(caption.Y / 2);
        var color = BorderColor;

        // the top edge leaves a gap for the caption, so it works on any background
        float gapStart = CaptionInset;
        float gapEnd = Text.Length > 0 ? MathF.Min(CaptionInset + caption.X + 2 * CaptionGap, Size.X) : CaptionInset;
        ctx.FillRect(pos + new Vector2(0, top), new Vector2(gapStart, 1), color);
        ctx.FillRect(pos + new Vector2(gapEnd, top), new Vector2(MathF.Max(Size.X - gapEnd, 0), 1), color);
        ctx.FillRect(pos + new Vector2(0, top), new Vector2(1, Size.Y - top), color);
        ctx.FillRect(pos + new Vector2(Size.X - 1, top), new Vector2(1, Size.Y - top), color);
        ctx.FillRect(pos + new Vector2(0, Size.Y - 1), new Vector2(Size.X, 1), color);

        ctx.DrawText(Text, pos + new Vector2(CaptionInset + CaptionGap, 0), TextColor, FontSize);
    }
}
