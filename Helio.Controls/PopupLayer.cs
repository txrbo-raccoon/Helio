using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Window-sized layer above the control tree. Child positions are window coordinates.
/// </summary>
internal sealed class PopupLayer : Panel
{
    private static readonly Color DimColor = Color.FromArgb(96, 0, 0, 0);

    public HashSet<Control> Modal { get; } = [];

    // only popups are hittable, empty space falls through to the window
    public override Control? HitTest(Vector2 point)
    {
        for (int i = Children.Count - 1; i >= 0; i--)
        {
            if (Children[i].HitTest(point) is { } hit)
                return hit;
        }

        return null;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        ctx.PushClip(Vector2.Zero, Size);

        foreach (var popup in Children)
        {
            if (Modal.Contains(popup))
                ctx.FillRect(Vector2.Zero, Size, DimColor);

            popup.Draw(ctx);
        }

        ctx.PopClip();
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        base.OnLayout(text);

        // keep popups inside the window, once their sizes are known
        foreach (var popup in Children)
            popup.Position = Vector2.Clamp(popup.Position, Vector2.Zero, Vector2.Max(Size - popup.Size, Vector2.Zero));
    }
}
