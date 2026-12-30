using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Ring of dots that turns while something loads. Hide it with <see cref="Control.IsVisible"/> when it's done; hidden, it costs nothing.
/// </summary>
public class Throbber : Control
{
    private const int Dots = 8;
    private const int StepMs = 100;

    private Color? _fillColor;
    public Color FillColor { get => _fillColor ?? Styled(nameof(FillColor), Color.Empty); set => _fillColor = value; }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        float radius = MathF.Min(Size.X, Size.Y) / 2;
        float dot = radius / 5;
        var center = AbsolutePosition + Size / 2;
        var color = FillColor;
        int head = (int)(Environment.TickCount64 / StepMs % Dots);

        for (int i = 0; i < Dots; i++)
        {
            // the head is solid and each dot behind it fainter
            int age = (head - i + Dots) % Dots;
            var (sin, cos) = MathF.SinCos(MathF.Tau * i / Dots);
            Shapes.FillCircle(ctx, center + new Vector2(sin, -cos) * (radius - dot), dot, Color.FromArgb(color.A * (Dots - age) / Dots, color));
        }

        // drawing asks for the next frame, so it only animates while it's on screen
        (Root as Window)?.Invalidate();
    }
}
