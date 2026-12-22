using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum ChartKind
{
    Bar,
    Line
}

/// <summary>
/// Bar or line chart of <see cref="Values"/>, one slot each, with <see cref="Labels"/> under the slots and a value axis
/// on the left, for dashboards. Bind Values and Labels to collections or write them in the layout ("120; 80; 150").
/// </summary>
// shortcut: one series, no legend, axis or tooltips per point; add series when dashboards compare things
public class Chart : Control
{
    private const float Pad = 8;
    private const int GridLines = 4;

    public ChartKind Kind { get; set; }
    public string Title { get; set; } = "";
    public List<decimal> Values { get; } = [];
    public List<string> Labels { get; } = [];

    /// <summary>
    /// .NET format of the value axis, such as "N0" or "C0"
    /// </summary>
    public string Format { get; set; } = "N0";

    /// <summary>
    /// Culture name for the value axis; empty uses the current culture
    /// </summary>
    public string Culture { get; set; } = "";

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 12); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }
    private Color? _seriesColor;
    public Color SeriesColor { get => _seriesColor ?? Styled(nameof(SeriesColor), Color.Empty); set => _seriesColor = value; }
    private Color? _gridLineColor;
    public Color GridLineColor { get => _gridLineColor ?? Styled(nameof(GridLineColor), Color.Empty); set => _gridLineColor = value; }

    /// <summary>
    /// Axis range rounded out to steps of 1, 2 or 5 times a power of ten, always including zero
    /// </summary>
    internal static (decimal Bottom, decimal Top, decimal Step) Range(IReadOnlyList<decimal> values)
    {
        decimal max = values.Count == 0 ? 0 : Math.Max(values.Max(), 0);
        decimal min = values.Count == 0 ? 0 : Math.Min(values.Min(), 0);
        if (max == min)
            max = min + 1;

        double raw = (double)(max - min) / GridLines;
        double power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double nice = raw / power <= 1 ? 1 : raw / power <= 2 ? 2 : raw / power <= 5 ? 5 : 10;
        decimal step = (decimal)(nice * power);
        return (Math.Floor(min / step) * step, Math.Ceiling(max / step) * step, step);
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, BackgroundColor);
        ctx.PushClip(pos, Size);

        var color = TextColor;
        float top = pos.Y + Pad;
        if (Title.Length > 0)
        {
            var titleSize = ctx.MeasureText(Title, FontSize + 2);
            ctx.DrawText(Title, new Vector2(pos.X + (Size.X - titleSize.X) / 2, top), color, FontSize + 2);
            top += titleSize.Y + Pad / 2;
        }

        var (bottom, max, step) = Range(Values);
        var culture = Cultures.Get(Culture);
        var ticks = new List<(decimal Value, string Text)>();
        for (decimal value = bottom; value <= max; value += step)
            ticks.Add((value, value.ToString(Format, culture)));

        float axisWidth = ticks.Max(t => ctx.MeasureText(t.Text, FontSize).X) + 6;
        float lineHeight = ctx.MeasureText("0", FontSize).Y;
        var plot = new Vector2(pos.X + Pad + axisWidth, top + lineHeight / 2);
        var plotSize = Vector2.Max(new Vector2(Size.X - 2 * Pad - axisWidth, pos.Y + Size.Y - Pad - lineHeight - 4 - plot.Y), Vector2.One);
        float Y(decimal value) => plot.Y + plotSize.Y - (float)((value - bottom) / (max - bottom)) * plotSize.Y;

        foreach (var (value, text) in ticks)
        {
            float y = MathF.Round(Y(value));
            ctx.FillRect(new Vector2(plot.X, y), new Vector2(plotSize.X, 1), GridLineColor);
            var size = ctx.MeasureText(text, FontSize);
            ctx.DrawText(text, new Vector2(plot.X - 6 - size.X, y - size.Y / 2), color, FontSize);
        }

        if (Values.Count > 0)
        {
            float slot = plotSize.X / Values.Count;
            var series = SeriesColor;
            Vector2? previous = null;
            for (int i = 0; i < Values.Count; i++)
            {
                float center = plot.X + (i + 0.5f) * slot;
                float y = Y(Values[i]), zero = Y(0);
                if (Kind == ChartKind.Bar)
                {
                    float width = MathF.Max(slot * 0.6f, 1);
                    ctx.FillRect(new Vector2(center - width / 2, MathF.Min(y, zero)), new Vector2(width, MathF.Abs(zero - y)), series);
                }
                else
                {
                    var point = new Vector2(center, y);
                    if (previous is { } from)
                        ctx.DrawLine(from, point, series);
                    ctx.FillRect(point - new Vector2(2), new Vector2(5), series);
                    previous = point;
                }

                if (i < Labels.Count)
                {
                    var size = ctx.MeasureText(Labels[i], FontSize);
                    var labelPos = new Vector2(center - size.X / 2, plot.Y + plotSize.Y + 4);
                    ctx.PushClip(new Vector2(center - slot / 2, labelPos.Y), new Vector2(slot, size.Y));
                    ctx.DrawText(Labels[i], labelPos, color, FontSize);
                    ctx.PopClip();
                }
            }
        }

        ctx.PopClip();
        ctx.DrawRect(pos, Size, BorderColor);
    }
}
