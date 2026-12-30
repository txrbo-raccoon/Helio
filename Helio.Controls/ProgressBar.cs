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

    /// <summary>
    /// Shows a block running along the bar instead of <see cref="Value"/>, for work of unknown length
    /// </summary>
    public bool Indeterminate { get; set; }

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
        if (Indeterminate)
            DrawRunningBlock(ctx, pos + Vector2.One, Size - new Vector2(2));
        else
            ctx.FillRect(pos + Vector2.One, new Vector2((Size.X - 2) * ratio, Size.Y - 2), FillColor);
        ctx.DrawRect(pos, Size, BorderColor);
    }

    private void DrawRunningBlock(IRenderContext ctx, Vector2 pos, Vector2 size)
    {
        const int cycleMs = 1500;
        float width = size.X * 0.3f;
        // from just outside the left edge to just outside the right one
        float left = Environment.TickCount64 % cycleMs / (float)cycleMs * (size.X + width) - width;

        ctx.PushClip(pos, size);
        ctx.FillRect(pos + new Vector2(left, 0), new Vector2(width, size.Y), FillColor);
        ctx.PopClip();

        // drawing asks for the next frame, so it only animates while it's on screen
        (Root as Window)?.Invalidate();
    }
}
