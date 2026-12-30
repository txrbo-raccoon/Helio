using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Panel under a header that folds it away. Collapsed, only the header keeps its height, so docked and flowing siblings close up.
/// Children are placed from under the header.
/// </summary>
public class Expander : Panel
{
    protected override bool IsTabStopByDefault => true;
    protected internal override bool AcceptsEnter => true;

    private const float TextInset = 24;

    public string Text { get; set; } = "";

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private float? _headerHeight;
    public float HeaderHeight { get => _headerHeight ?? Styled(nameof(HeaderHeight), 28f); set => _headerHeight = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _headerColor;
    public Color HeaderColor { get => _headerColor ?? Styled(nameof(HeaderColor), Color.Empty); set => _headerColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    private bool _expanded = true;

    public bool Expanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value)
                return;

            _expanded = value;

            // a hidden control must not keep taking the keys
            if (!value && Root is Window window)
            {
                for (var control = window.Focused?.Parent; control is not null; control = control.Parent)
                {
                    if (control == this)
                        window.Focus(this);
                }
            }

            ExpandedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ExpandedChanged;

    // Size.Y is the header's while folded; this is what unfolding goes back to
    private float _fullHeight;
    private bool _folded;
    private bool _folding;
    private bool _pressedHeader;

    /// <summary>
    /// Height with the content showing, which is what layouts store
    /// </summary>
    internal float FullHeight => _folded ? _fullHeight : Size.Y;

    protected internal override Vector2 ClientSize => _expanded ? Size : new Vector2(Size.X, MathF.Min(HeaderHeight, Size.Y));

    protected internal override Vector2 ContentOffset => new(0, HeaderHeight);

    protected internal override (Vector2 Position, Vector2 Size) DockArea =>
        (new Vector2(1, 0), Vector2.Max(Size - new Vector2(2, HeaderHeight + 1), Vector2.Zero));

    protected internal override void OnLayout(ITextMeasurer text)
    {
        // the parent decides the height of one docked to a side or filling
        bool folds = !_expanded && Dock is (DockStyle.None or DockStyle.Top or DockStyle.Bottom);
        if (folds && !_folded)
            _fullHeight = Size.Y;
        if (folds || _folded)
        {
            _folding = true;
            Size = new Vector2(Size.X, folds ? HeaderHeight : _fullHeight);
            _folding = false;
        }

        _folded = folds;
        base.OnLayout(text);
    }

    protected internal override void OnResize(Vector2 oldSize)
    {
        // folding isn't a resize for anchored children; one made while folded counts for the full height
        if (_folding)
            oldSize.Y = Size.Y;
        else if (_folded)
            _fullHeight += Size.Y - oldSize.Y;

        base.OnResize(oldSize);
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button) =>
        _pressedHeader = position.Y < AbsolutePosition.Y + HeaderHeight;

    protected internal override void OnClick()
    {
        if (_pressedHeader)
            Expanded = !Expanded;
    }

    protected internal override void OnKeyDown(Key key)
    {
        if (key is Key.Space or Key.Enter)
            Expanded = !Expanded;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);

        var pos = AbsolutePosition;
        var header = new Vector2(Size.X, MathF.Min(HeaderHeight, Size.Y));
        ctx.FillRect(pos, header, HeaderColor);

        var arrow = pos + new Vector2(TextInset / 2, MathF.Round(header.Y / 2));
        if (_expanded)
            Shapes.FillArrow(ctx, arrow, up: false, TextColor);
        else
            Shapes.FillSideArrow(ctx, arrow, left: false, TextColor);

        ctx.DrawText(Text, pos + new Vector2(TextInset, (header.Y - ctx.MeasureText(Text, FontSize).Y) / 2), TextColor, FontSize);
        ctx.DrawRect(pos, _expanded ? Size : header, BorderColor);
    }
}
