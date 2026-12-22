using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public class ProgressBar : Control
{
    public float Minimum { get; set; }
    public float Maximum { get; set; } = 100;

    private float _value;

    /// <summary>
    /// Kept between <see cref="Minimum"/> and <see cref="Maximum"/> when read, so the three can be set in any order
    /// </summary>
    public float Value
    {
        get => MathF.Min(MathF.Max(_value, Minimum), Maximum);
        set => _value = value;
    }

    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _fillColor;
    public Color FillColor { get => _fillColor ?? Styled(nameof(FillColor), Color.Empty); set => _fillColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        float ratio = Maximum > Minimum ? (Value - Minimum) / (Maximum - Minimum) : 0;

        ctx.FillRect(pos, Size, BackgroundColor);
        ctx.FillRect(pos + Vector2.One, new Vector2((Size.X - 2) * ratio, Size.Y - 2), FillColor);
        ctx.DrawRect(pos, Size, BorderColor);
    }
}
