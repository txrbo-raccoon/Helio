using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Horizontal value picker: drag or click the track, arrows/Home/End, or the wheel
/// </summary>
public class Slider : Control
{
    protected internal override bool? PansOnTouch => false;

    protected override bool IsTabStopByDefault => true;

    private const float ThumbRadius = 8;
    private const float TrackHeight = 4;

    public float Minimum { get; set; }
    public float Maximum { get; set; } = 100;

    /// <summary>
    /// Step for arrow keys and the wheel
    /// </summary>
    public float SmallChange { get; set; } = 1;

    private float _value;

    /// <summary>
    /// Kept between <see cref="Minimum"/> and <see cref="Maximum"/> when read, so the three can be set in any order
    /// </summary>
    public float Value
    {
        get => MathF.Min(MathF.Max(_value, Minimum), Maximum);
        set
        {
            float old = Value;
            _value = value;
            if (Value != old)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ValueChanged;

    private Color? _trackColor;
    public Color TrackColor { get => _trackColor ?? Styled(nameof(TrackColor), Color.Empty); set => _trackColor = value; }
    private Color? _fillColor;
    public Color FillColor { get => _fillColor ?? Styled(nameof(FillColor), Color.Empty); set => _fillColor = value; }
    private Color? _thumbColor;
    public Color ThumbColor { get => _thumbColor ?? Styled(nameof(ThumbColor), Color.Empty); set => _thumbColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    private float Ratio => Maximum > Minimum ? (Value - Minimum) / (Maximum - Minimum) : 0;

    // the thumb center travels between these, so it never leaves the control
    private float TrackStart => AbsolutePosition.X + ThumbRadius;
    private float TrackWidth => MathF.Max(Size.X - 2 * ThumbRadius, 1);

    private void SetFromX(float x) =>
        Value = Minimum + Math.Clamp((x - TrackStart) / TrackWidth, 0, 1) * (Maximum - Minimum);

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button == MouseButton.Left)
            SetFromX(position.X);
    }

    protected internal override void OnMouseMove(Vector2 position)
    {
        if (IsPressed)
            SetFromX(position.X);
    }

    protected internal override void OnKeyDown(Key key)
    {
        switch (key)
        {
            case Key.Left or Key.Down: Value -= SmallChange; break;
            case Key.Right or Key.Up: Value += SmallChange; break;
            case Key.Home: Value = Minimum; break;
            case Key.End: Value = Maximum; break;
        }
    }

    protected internal override bool OnMouseWheel(Vector2 delta)
    {
        Value += delta.Y * SmallChange;
        return true;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        float centerY = AbsolutePosition.Y + Size.Y / 2;
        var trackPos = new Vector2(TrackStart, centerY - TrackHeight / 2);
        float filled = Ratio * TrackWidth;

        ctx.FillRect(trackPos, new Vector2(TrackWidth, TrackHeight), TrackColor);
        ctx.FillRect(trackPos, new Vector2(filled, TrackHeight), FillColor);

        var thumb = new Vector2(TrackStart + filled, centerY);
        Shapes.FillCircle(ctx, thumb, ThumbRadius, BorderColor);
        Shapes.FillCircle(ctx, thumb, ThumbRadius - 1, ThumbColor);
    }
}
