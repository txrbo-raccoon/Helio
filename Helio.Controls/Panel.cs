using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public class Panel : Control
{
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Transparent); set => _backgroundColor = value; }

    private readonly List<Control> _children = [];
    public IReadOnlyList<Control> Children => _children;

    public void Add(Control child)
    {
        if (child.Parent is not null)
            throw new InvalidOperationException("Control already has a parent");

        child.Parent = this;
        _children.Add(child);
        child.OnCreate();
    }

    // children are drawn first to last, so the end of the list is the front
    internal void MoveChild(Control child, bool toFront)
    {
        if (!_children.Remove(child))
            return;

        if (toFront)
            _children.Add(child);
        else
            _children.Insert(0, child);
    }

    public bool Remove(Control child)
    {
        if (!_children.Remove(child))
            return false;

        child.OnDestroy();
        child.Parent = null;
        return true;
    }

    /// <summary>
    /// Shift applied to every child, used for scrolling
    /// </summary>
    protected internal virtual Vector2 ContentOffset => Vector2.Zero;

    /// <summary>
    /// Area from the top-left corner where children are visible and hittable; smaller than Size when scrollbars take room
    /// </summary>
    protected internal virtual Vector2 ClientSize => Size;

    public override Control? HitTest(Vector2 point)
    {
        if (base.HitTest(point) is null)
            return null;

        var local = point - AbsolutePosition;
        var client = ClientSize;
        if (local.X >= client.X || local.Y >= client.Y)
            return this;

        // last drawn is on top
        for (int i = _children.Count - 1; i >= 0; i--)
        {
            if (_children[i].HitTest(point) is { } hit)
                return hit;
        }

        return this;
    }

    /// <summary>
    /// Rectangle docked children share, in this panel's coordinates
    /// </summary>
    protected internal virtual (Vector2 Position, Vector2 Size) DockArea => (Vector2.Zero, ClientSize);

    // children first, so auto-sized ones are measured before they are docked
    protected internal override void OnLayout(ITextMeasurer text)
    {
        foreach (var child in _children)
            child.OnLayout(text);

        ArrangeDocked();
    }

    /// <summary>
    /// Room the docked children left free after the last arrangement, what a Fill child gets
    /// </summary>
    internal Vector2 DockFreeSpace { get; private set; }

    /// <summary>
    /// Places docked children in order: each takes an edge of what earlier ones left, Fill takes the rest
    /// </summary>
    internal void ArrangeDocked()
    {
        var (pos, size) = DockArea;

        foreach (var child in _children)
        {
            if (child.Dock == DockStyle.None || !child.IsVisible)
                continue;

            // the margin is kept free around the child inside the slot it takes
            float m = child.Margin;
            var own = child.Size + new Vector2(2 * m);
            var inset = new Vector2(m);
            switch (child.Dock)
            {
                case DockStyle.Top:
                    child.Position = pos + inset;
                    child.Size = new Vector2(size.X - 2 * m, own.Y - 2 * m);
                    pos.Y += own.Y;
                    size.Y -= own.Y;
                    break;
                case DockStyle.Bottom:
                    child.Position = new Vector2(pos.X, pos.Y + size.Y - own.Y) + inset;
                    child.Size = new Vector2(size.X - 2 * m, own.Y - 2 * m);
                    size.Y -= own.Y;
                    break;
                case DockStyle.Left:
                    child.Position = pos + inset;
                    child.Size = new Vector2(own.X - 2 * m, size.Y - 2 * m);
                    pos.X += own.X;
                    size.X -= own.X;
                    break;
                case DockStyle.Right:
                    child.Position = new Vector2(pos.X + size.X - own.X, pos.Y) + inset;
                    child.Size = new Vector2(own.X - 2 * m, size.Y - 2 * m);
                    size.X -= own.X;
                    break;
                case DockStyle.Fill:
                    child.Position = pos + inset;
                    child.Size = size - 2 * inset;
                    break;
            }

            size = Vector2.Max(size, Vector2.Zero);
        }

        DockFreeSpace = size;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        if (BackgroundColor.A > 0)
            ctx.FillRect(AbsolutePosition, Size, BackgroundColor);

        ctx.PushClip(AbsolutePosition, ClientSize);

        foreach (var child in _children)
            child.Draw(ctx);

        ctx.PopClip();
    }

    protected internal override void OnResize(Vector2 oldSize)
    {
        var delta = Size - oldSize;

        foreach (var child in _children)
        {
            if (child.Dock == DockStyle.None)
                child.ApplyAnchor(delta);
        }

        // right away, so nested docked panels follow in the same pass
        ArrangeDocked();
    }

    protected internal override void OnDestroy()
    {
        foreach (var child in _children)
            child.OnDestroy();
    }
}
