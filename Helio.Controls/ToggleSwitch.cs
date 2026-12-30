using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// A <see cref="CheckBox"/> drawn as an on/off switch, easier to hit with a finger. <see cref="CheckBox.CheckColor"/> fills it when on.
/// </summary>
public class ToggleSwitch : CheckBox
{
    private const float TextGap = 8;

    private Vector2 Track => new(MathF.Round((FontSize + 6) * 1.8f), FontSize + 6);

    protected internal override void OnLayout(ITextMeasurer text)
    {
        var textSize = text.MeasureText(Text, FontSize);
        Size = new Vector2(Track.X + (Text.Length > 0 ? TextGap + textSize.X : 0), MathF.Max(Track.Y, textSize.Y));
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var track = Track;
        var pos = AbsolutePosition + new Vector2(0, MathF.Round((Size.Y - track.Y) / 2));
        float radius = track.Y / 2;

        Shapes.FillPill(ctx, pos, track, BorderColor);
        Shapes.FillPill(ctx, pos + Vector2.One, track - new Vector2(2), Checked ? CheckColor : BoxColor);
        Shapes.FillCircle(ctx, pos + new Vector2(Checked ? track.X - radius : radius, radius), radius - 4, Checked ? BoxColor : BorderColor);

        var textSize = ctx.MeasureText(Text, FontSize);
        ctx.DrawText(Text, AbsolutePosition + new Vector2(track.X + TextGap, (Size.Y - textSize.Y) / 2), TextColor, FontSize);
    }
}
