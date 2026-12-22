using System.Drawing;
using System.Numerics;
using Helio.Controls;
using Helio.Rendering;

namespace Helio.Balloon;

/// <summary>
/// Small button with a down arrow that opens a property editor popup
/// </summary>
public class DropDownButton : Control
{
    public event EventHandler? Click;

    protected override void OnClick() => Click?.Invoke(this, EventArgs.Empty);

    protected override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, Styled("BackgroundColor", Color.LightGray));
        ctx.DrawRect(pos, Size, Styled("BorderColor", Color.Gray));

        var tip = pos + Size / 2 + new Vector2(0, 2);
        for (int row = 0; row < 4; row++)
            ctx.FillRect(new Vector2(tip.X - row, tip.Y - row), new Vector2(2 * row + 1, 1), Styled("TextColor", Color.Black));
    }
}

/// <summary>
/// Base for the WinForms-like pickers: clickable zones, the selected ones filled with the accent color
/// </summary>
public abstract class ZonePicker : Control
{
    protected abstract IEnumerable<(RectangleF Zone, bool Selected, string? Text)> Zones { get; }

    protected abstract void OnZoneClick(int index);

    protected override void OnMouseDown(Vector2 position, MouseButton button)
    {
        var local = position - AbsolutePosition;
        int index = 0;
        foreach (var (zone, _, _) in Zones)
        {
            if (button == MouseButton.Left && zone.Contains(local.X, local.Y))
            {
                OnZoneClick(index);
                return;
            }

            index++;
        }
    }

    protected override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, Styled("BackgroundColor", Color.White));
        ctx.DrawRect(pos, Size, Styled("BorderColor", Color.Gray));

        var accent = Styled("CheckColor", Color.DodgerBlue);
        var idle = Styled("ZoneColor", Color.LightGray);
        var text = Styled("TextColor", Color.Black);

        foreach (var (zone, selected, label) in Zones)
        {
            var zonePos = pos + new Vector2(zone.X, zone.Y);
            var zoneSize = new Vector2(zone.Width, zone.Height);
            ctx.FillRect(zonePos, zoneSize, selected ? accent : idle);

            if (label is not null)
            {
                var measured = ctx.MeasureText(label, 12);
                ctx.DrawText(label, zonePos + (zoneSize - measured) / 2, selected ? Color.White : text, 12);
            }
        }
    }
}

/// <summary>
/// Anchor picker: a box for the control and one bar per edge, toggled by clicking
/// </summary>
public class AnchorEditor : ZonePicker
{
    private static readonly Anchor[] Edges = [Anchor.Top, Anchor.Bottom, Anchor.Left, Anchor.Right];

    private readonly Action<Anchor> _changed;
    private Anchor _value;

    public AnchorEditor(Anchor value, Action<Anchor> changed)
    {
        _value = value;
        _changed = changed;
        Size = new Vector2(120, 120);
    }

    public Anchor Value => _value;

    protected override IEnumerable<(RectangleF, bool, string?)> Zones
    {
        get
        {
            yield return (new RectangleF(55, 6, 10, 38), _value.HasFlag(Anchor.Top), null);
            yield return (new RectangleF(55, 76, 10, 38), _value.HasFlag(Anchor.Bottom), null);
            yield return (new RectangleF(6, 55, 38, 10), _value.HasFlag(Anchor.Left), null);
            yield return (new RectangleF(76, 55, 38, 10), _value.HasFlag(Anchor.Right), null);
        }
    }

    protected override void OnZoneClick(int index)
    {
        _value ^= Edges[index];
        _changed(_value);
    }

    protected override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);
        // the control being anchored
        ctx.DrawRect(AbsolutePosition + new Vector2(44, 44), new Vector2(32, 32), Styled("TextColor", Color.Black));
    }
}

/// <summary>
/// Dock picker: edges around a Fill center, plus None; picking one closes the popup
/// </summary>
public class DockEditor : ZonePicker
{
    private static readonly DockStyle[] Styles = [DockStyle.Top, DockStyle.Left, DockStyle.Fill, DockStyle.Right, DockStyle.Bottom, DockStyle.None];

    private readonly DockStyle _value;
    private readonly Action<DockStyle> _picked;

    public DockEditor(DockStyle value, Action<DockStyle> picked)
    {
        _value = value;
        _picked = picked;
        Size = new Vector2(120, 146);
    }

    protected override IEnumerable<(RectangleF, bool, string?)> Zones
    {
        get
        {
            yield return (new RectangleF(4, 4, 112, 22), _value == DockStyle.Top, null);
            yield return (new RectangleF(4, 28, 22, 64), _value == DockStyle.Left, null);
            yield return (new RectangleF(28, 28, 64, 64), _value == DockStyle.Fill, null);
            yield return (new RectangleF(94, 28, 22, 64), _value == DockStyle.Right, null);
            yield return (new RectangleF(4, 94, 112, 22), _value == DockStyle.Bottom, null);
            yield return (new RectangleF(4, 120, 112, 22), _value == DockStyle.None, "None");
        }
    }

    protected override void OnZoneClick(int index) => _picked(Styles[index]);
}
