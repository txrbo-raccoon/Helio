using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Horizontal strip of top-level menus. Usually placed at the top with Anchor Top, Left, Right.
/// </summary>
[LayoutContent(nameof(Items))]
public class MenuBar : Control
{
    private const float ItemPadding = 10;

    public List<MenuItem> Items { get; } = [];

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _highlightColor;
    public Color HighlightColor { get => _highlightColor ?? Styled(nameof(HighlightColor), Color.Empty); set => _highlightColor = value; }

    // item spans measured on layout, relative to the bar
    private readonly List<(float X, float Width)> _spans = [];
    private int _hover = -1;
    private int _openIndex = -1;
    private Control? _popup;

    public MenuBar()
    {
        Size = new Vector2(0, 24);
    }

    private int ItemAt(Vector2 point)
    {
        float x = point.X - AbsolutePosition.X;
        return _spans.FindIndex(span => x >= span.X && x < span.X + span.Width);
    }

    protected internal override void OnMouseMove(Vector2 position)
    {
        _hover = ItemAt(position);

        // with a menu open, sliding over another item switches to it
        if (_openIndex >= 0 && _hover >= 0 && _hover != _openIndex)
            Open(_hover);
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        int index = ItemAt(position);
        if (index < 0 || button != MouseButton.Left)
            return;

        if (index == _openIndex)
        {
            Close();
            return;
        }

        var item = Items[index];
        if (!item.Enabled)
            return;

        if (item.Items.Count > 0)
            Open(index);
        else
            item.PerformClick();
    }

    private void Open(int index)
    {
        Close();

        if (Root is not Window window || Items[index] is not { Enabled: true, Items.Count: > 0 } item)
            return;

        var popup = new MenuPopup(item.Items) { Bar = this };
        _popup = popup;
        _openIndex = index;

        window.ShowPopup(popup, AbsolutePosition + new Vector2(_spans[index].X, Size.Y), owner: this, closed: () =>
        {
            if (_popup != popup)
                return;

            _popup = null;
            _openIndex = -1;
        });
    }

    /// <summary>
    /// Opens the item whose access key this is, or clicks it when it has no submenu
    /// </summary>
    internal bool TryAccessKey(Key key)
    {
        int index = Items.FindIndex(x => x.Enabled && x.AccessKey == key);
        if (index < 0)
            return false;

        if (Items[index].Items.Count > 0)
            OpenByKeyboard(index);
        else
            Items[index].PerformClick();

        return true;
    }

    /// <summary>
    /// Opens the previous or next menu that has items, wrapping around, as Left/Right do in an open menu
    /// </summary>
    internal void OpenAdjacent(int step)
    {
        for (int n = 1; n <= Items.Count; n++)
        {
            int index = ((_openIndex + step * n) % Items.Count + Items.Count) % Items.Count;
            if (Items[index] is { Enabled: true, Items.Count: > 0 })
            {
                OpenByKeyboard(index);
                return;
            }
        }
    }

    private void OpenByKeyboard(int index)
    {
        Open(index);
        (_popup as MenuPopup)?.HighlightFirst();
    }

    private void Close()
    {
        if (_popup is not null && Root is Window window)
            window.ClosePopup(_popup);
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        _spans.Clear();
        float x = 0;

        foreach (var item in Items)
        {
            float width = text.MeasureText(item.DisplayText, FontSize).X + 2 * ItemPadding;
            _spans.Add((x, width));
            x += width;
        }
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, BackgroundColor);

        // Items may have changed since the last layout
        for (int index = 0; index < Math.Min(Items.Count, _spans.Count); index++)
        {
            var item = Items[index];
            var (x, width) = _spans[index];

            if (index == _openIndex || (IsHovered && index == _hover && item.Enabled))
                ctx.FillRect(pos + new Vector2(x, 0), new Vector2(width, Size.Y), HighlightColor);

            var color = item.Enabled && Enabled ? TextColor : Styled("DisabledTextColor", Color.Gray);
            float lineHeight = ctx.MeasureText(item.DisplayText, FontSize).Y;
            item.DrawText(ctx, pos + new Vector2(x + ItemPadding, (Size.Y - lineHeight) / 2), color, FontSize);
        }
    }
}
