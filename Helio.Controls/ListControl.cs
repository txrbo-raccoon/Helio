using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Base for controls that draw a vertical list of selectable rows: scrolling, selection, keyboard and painting
/// </summary>
public abstract class ListControl : Control
{
    protected internal override bool? PansOnTouch => true;

    protected override bool IsTabStopByDefault => true;

    private const float TextInset = 4;

    private readonly ScrollState _scroll = new();
    private float _contentWidth;
    private int _hoverRow = -1;

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private float? _rowHeight;
    public float RowHeight { get => _rowHeight ?? Styled(nameof(RowHeight), 22f); set => _rowHeight = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }
    private Color? _selectionColor;
    public Color SelectionColor { get => _selectionColor ?? Styled(nameof(SelectionColor), Color.Empty); set => _selectionColor = value; }
    private Color? _selectedTextColor;
    public Color SelectedTextColor { get => _selectedTextColor ?? Styled(nameof(SelectedTextColor), Color.Empty); set => _selectedTextColor = value; }

    protected abstract int RowCount { get; }

    /// <summary>
    /// Selected row index, -1 when nothing visible is selected
    /// </summary>
    protected abstract int SelectedRow { get; set; }

    /// <summary>
    /// Called first by every draw and input handler, so subclasses can rebuild their rows
    /// </summary>
    protected virtual void UpdateRows() {}

    /// <summary>
    /// Width a row needs; the widest one sets the horizontal scroll range
    /// </summary>
    protected virtual float RowWidth(int row, ITextMeasurer text) => 0;

    protected abstract void DrawRow(IRenderContext ctx, int row, Vector2 position, Vector2 size, Color textColor);

    /// <param name="x">Distance from the row's left edge</param>
    protected virtual void OnRowClick(int row, float x) => SelectedRow = row;

    private Vector2 Content => new(_contentWidth, RowCount * RowHeight);

    protected void ScrollToRow(int row) =>
        _scroll.ScrollIntoView(1, row * RowHeight, (row + 1) * RowHeight, Content, Size);

    /// <summary>
    /// Draws text vertically centered in a row
    /// </summary>
    protected void DrawRowText(IRenderContext ctx, string text, Vector2 rowPosition, float indent, Color color)
    {
        float lineHeight = ctx.MeasureText(text, FontSize).Y;
        ctx.DrawText(text, rowPosition + new Vector2(indent + TextInset, (RowHeight - lineHeight) / 2), color, FontSize);
    }

    /// <summary>
    /// Text width plus the insets <see cref="DrawRowText"/> leaves
    /// </summary>
    protected float RowTextWidth(ITextMeasurer text, string value, float indent) => indent + text.MeasureText(value, FontSize).X + 2 * TextInset;

    // shortcut: measures every row each layout, cache widths if lists with thousands of items get slow
    protected internal override void OnLayout(ITextMeasurer text)
    {
        UpdateRows();
        float width = 0;
        for (int row = 0; row < RowCount; row++)
            width = MathF.Max(width, RowWidth(row, text));
        _contentWidth = width;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        UpdateRows();

        var pos = AbsolutePosition;
        var content = Content;
        _scroll.Clamp(content, Size);

        var client = ScrollState.Client(content, Size);

        ctx.FillRect(pos, Size, BackgroundColor);
        ctx.PushClip(pos, Size);
        _scroll.Draw(ctx, pos, Size, content, Styled("ScrollbarTrackColor", Color.Empty), Styled("ScrollbarThumbColor", Color.Empty));
        ctx.PushClip(pos, client);

        int first = (int)(_scroll.Offset.Y / RowHeight);
        int last = Math.Min(RowCount - 1, (int)((_scroll.Offset.Y + client.Y) / RowHeight));
        int selected = SelectedRow;
        var rowSize = new Vector2(MathF.Max(client.X, _contentWidth), RowHeight);
        var hoverColor = Styled("RowHoverColor", Color.Empty);

        for (int row = first; row <= last; row++)
        {
            var rowPos = pos + new Vector2(-_scroll.Offset.X, row * RowHeight - _scroll.Offset.Y);
            bool isSelected = row == selected;

            if (isSelected)
                ctx.FillRect(rowPos, rowSize, SelectionColor);
            else if (IsHovered && row == _hoverRow)
                ctx.FillRect(rowPos, rowSize, hoverColor);

            var color = isSelected ? SelectedTextColor : TextColor;
            DrawRow(ctx, row, rowPos, rowSize, color);
        }

        ctx.PopClip();
        ctx.PopClip();
        ctx.DrawRect(pos, Size, BorderColor);
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        UpdateRows();

        var pos = AbsolutePosition;
        if (_scroll.MouseDown(position, pos, Size, Content) || button != MouseButton.Left)
            return;

        int row = RowAt(position);
        if (row < 0)
            return;

        OnRowClick(row, position.X - pos.X + _scroll.Offset.X);

        if (SelectedRow == row)
            ScrollToRow(row);
    }

    private int RowAt(Vector2 position)
    {
        var local = position - AbsolutePosition;
        var client = ScrollState.Client(Content, Size);
        int row = (int)MathF.Floor((local.Y + _scroll.Offset.Y) / RowHeight);
        return local.X < client.X && local.Y < client.Y && row >= 0 && row < RowCount ? row : -1;
    }

    protected internal override void OnMouseMove(Vector2 position)
    {
        UpdateRows();
        if (_scroll.IsDragging)
            _scroll.MouseMove(position, AbsolutePosition, Size, Content);
        else
            _hoverRow = RowAt(position);
    }

    protected internal override void OnMouseUp(Vector2 position, MouseButton button) => _scroll.MouseUp();

    protected internal override bool OnMouseWheel(Vector2 delta)
    {
        UpdateRows();
        return _scroll.Wheel(delta, Content, Size);
    }

    protected internal override void OnKeyDown(Key key)
    {
        UpdateRows();
        if (RowCount == 0)
            return;

        int? row = key switch
        {
            Key.Up => Math.Max(SelectedRow - 1, 0),
            Key.Down => SelectedRow + 1,
            Key.Home => 0,
            Key.End => RowCount - 1,
            _ => null
        };

        if (row is not { } target)
            return;

        target = Math.Min(target, RowCount - 1);
        SelectedRow = target;
        ScrollToRow(target);
    }
}
