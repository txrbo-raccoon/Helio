using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Page of a <see cref="TabControl"/>; <see cref="Text"/> is its tab title. The tab control sets its position, size and visibility.
/// </summary>
public class TabPage : Panel
{
    public string Text { get; set; } = "";

    /// <summary>
    /// Image file shown above the title in tabs placed at the bottom; relative paths go through <see cref="Assets"/>
    /// </summary>
    public string Image { get; set; } = "";

    // the first size comes from the TabControl, not a resize: children keep their declared layout
    protected internal override void OnResize(Vector2 oldSize)
    {
        if (oldSize != Vector2.Zero)
            base.OnResize(oldSize);
    }
}

public enum TabPlacement
{
    Top,
    /// <summary>
    /// A navigation bar for phones: equal tabs, as tall as a finger, with <see cref="TabPage.Image"/> above the title
    /// </summary>
    Bottom
}

/// <summary>
/// Row of tabs over its <see cref="TabPage"/> children; only the selected page is visible
/// </summary>
public class TabControl : Panel
{
    protected override bool IsTabStopByDefault => true;

    public const float HeaderHeight = 28;
    private const float TabPadding = 12;
    private const float BottomHeight = 56;
    private const float ArrowWidth = 24;
    private const float ImageSize = 24;

    public TabPlacement TabPlacement { get; set; }
    private bool IsBottom => TabPlacement == TabPlacement.Bottom;

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _tabColor;
    public Color TabColor { get => _tabColor ?? Styled(nameof(TabColor), Color.Empty); set => _tabColor = value; }
    private Color? _selectedTabColor;
    public Color SelectedTabColor { get => _selectedTabColor ?? Styled(nameof(SelectedTabColor), Color.Empty); set => _selectedTabColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    // tab spans measured on layout, relative to the control
    private readonly List<(float X, float Width)> _tabs = [];

    public IEnumerable<TabPage> Pages => Children.OfType<TabPage>();

    // headers wider than the control scroll, between two arrows on the right
    private bool _overflows;
    private float _scroll;
    private (int Index, float Width) _shown = (-1, 0);
    private float TabsWidth => _overflows ? MathF.Max(Size.X - 2 * ArrowWidth, 0) : Size.X;

    // the page area; children that aren't pages dock into it too
    protected internal override (Vector2 Position, Vector2 Size) DockArea => IsBottom
        ? (Vector2.Zero, Vector2.Max(Size - new Vector2(0, BottomHeight), Vector2.Zero))
        : (new Vector2(1, HeaderHeight), Vector2.Max(Size - new Vector2(2, HeaderHeight + 1), Vector2.Zero));

    private int _selectedIndex;

    /// <summary>
    /// Index among the <see cref="TabPage"/> children; -1 when there are none
    /// </summary>
    public int SelectedIndex
    {
        get => Math.Min(_selectedIndex, Pages.Count() - 1);
        set
        {
            int old = SelectedIndex;
            _selectedIndex = Math.Max(value, 0);
            if (SelectedIndex != old)
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public TabPage? SelectedPage => Pages.ElementAtOrDefault(SelectedIndex);

    public event EventHandler? SelectedIndexChanged;

    /// <summary>
    /// Index of the tab header under the point (window coordinates), or -1
    /// </summary>
    public int TabAt(Vector2 point)
    {
        var local = point - AbsolutePosition;
        float top = IsBottom ? Size.Y - BottomHeight : 0;
        if (local.Y < top || local.Y >= top + (IsBottom ? BottomHeight : HeaderHeight) || local.X >= TabsWidth)
            return -1;

        return _tabs.FindIndex(tab => local.X >= tab.X && local.X < tab.X + tab.Width);
    }

    /// <summary>
    /// Scrolls the tab headers when the point (window coordinates) is on one of the arrows shown when they don't fit
    /// </summary>
    public bool ScrollTabsAt(Vector2 point)
    {
        var local = point - AbsolutePosition;
        if (!_overflows || local.Y < 0 || local.Y >= HeaderHeight || local.X < TabsWidth || local.X >= Size.X)
            return false;

        _scroll += (local.X < TabsWidth + ArrowWidth ? -0.8f : 0.8f) * TabsWidth;
        return true;
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button == MouseButton.Left && ScrollTabsAt(position))
            return;

        int index = TabAt(position);
        if (button == MouseButton.Left && index >= 0)
            SelectedIndex = index;
    }

    protected internal override void OnKeyDown(Key key)
    {
        if (key == Key.Left && SelectedIndex > 0)
            SelectedIndex--;
        else if (key == Key.Right)
            SelectedIndex = Math.Min(SelectedIndex + 1, Pages.Count() - 1);
    }

    protected internal override bool OnMouseWheel(Vector2 delta)
    {
        // hovered itself, not through a page: the wheel is over the headers
        if (!IsHovered || !_overflows)
            return false;

        _scroll -= (delta.Y - delta.X) * ScrollState.WheelStep;
        return true;
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        int count = Pages.Count();
        int selected = SelectedIndex;
        var widths = Pages.Select(page => IsBottom ? Size.X / count : text.MeasureText(page.Text, FontSize).X + 2 * TabPadding).ToList();
        float total = widths.Sum();
        _overflows = !IsBottom && total > Size.X;

        // only after a change, so the headers can be scrolled away from the selected one
        if (selected >= 0 && (selected, Size.X) != _shown)
        {
            float start = widths.Take(selected).Sum();
            _scroll = MathF.Min(MathF.Max(_scroll, start + widths[selected] - TabsWidth), start);
            _shown = (selected, Size.X);
        }

        _scroll = Math.Clamp(_scroll, 0, MathF.Max(total - TabsWidth, 0));

        _tabs.Clear();
        float x = -_scroll;
        int index = 0;
        foreach (var page in Pages)
        {
            _tabs.Add((x, widths[index]));
            x += widths[index];

            (page.Position, page.Size) = DockArea;
            page.IsVisible = index++ == selected;
        }

        base.OnLayout(text);
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);

        if (IsBottom)
            DrawBottomTabs(ctx);
        else
            DrawTopTabs(ctx);
    }

    private void DrawTopTabs(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        int selected = SelectedIndex;
        int index = 0;

        var contentPos = pos + new Vector2(0, HeaderHeight);
        ctx.DrawRect(contentPos, Size - new Vector2(0, HeaderHeight), BorderColor);

        ctx.PushClip(pos, new Vector2(TabsWidth, HeaderHeight + 1));
        foreach (var page in Pages)
        {
            if (index >= _tabs.Count)
                break;

            var (x, width) = _tabs[index];
            bool isSelected = index++ == selected;
            // the selected tab is taller and joins the page below it
            var tabPos = pos + new Vector2(x, isSelected ? 0 : 3);
            var tabSize = new Vector2(width, HeaderHeight - (isSelected ? 0 : 3));

            ctx.FillRect(tabPos, tabSize, isSelected ? SelectedTabColor : TabColor);
            ctx.DrawRect(tabPos, tabSize, BorderColor);

            float lineHeight = ctx.MeasureText(page.Text, FontSize).Y;
            ctx.DrawText(page.Text, tabPos + new Vector2(TabPadding, (tabSize.Y - lineHeight) / 2), TextColor, FontSize);
        }

        // reopen the border under the selected tab
        if (selected >= 0 && selected < _tabs.Count)
            ctx.FillRect(contentPos + new Vector2(_tabs[selected].X + 1, -1), new Vector2(_tabs[selected].Width - 2, 2), SelectedTabColor);
        ctx.PopClip();

        if (!_overflows)
            return;

        for (int i = 0; i < 2; i++)
        {
            var arrowPos = pos + new Vector2(TabsWidth + i * ArrowWidth, 0);
            ctx.FillRect(arrowPos, new Vector2(ArrowWidth, HeaderHeight), TabColor);
            ctx.DrawRect(arrowPos, new Vector2(ArrowWidth, HeaderHeight), BorderColor);
            Shapes.FillSideArrow(ctx, arrowPos + new Vector2(ArrowWidth, HeaderHeight) / 2, left: i == 0, TextColor);
        }
    }

    private void DrawBottomTabs(IRenderContext ctx)
    {
        var bar = AbsolutePosition + new Vector2(0, Size.Y - BottomHeight);
        var selectedColor = Styled("SelectedTabTextColor", TextColor);
        ctx.FillRect(bar, new Vector2(Size.X, BottomHeight), SelectedTabColor);
        ctx.FillRect(bar, new Vector2(Size.X, 1), BorderColor);

        foreach (var (page, (x, width)) in Pages.Zip(_tabs))
        {
            bool isSelected = page == SelectedPage;
            if (isSelected)
                ctx.FillRect(bar + new Vector2(x, 0), new Vector2(width, 3), selectedColor);

            var text = ctx.MeasureText(page.Text, FontSize);
            bool hasImage = page.Image.Length > 0;
            float top = (BottomHeight - text.Y - (hasImage ? ImageSize : 0)) / 2;
            if (hasImage)
                ctx.DrawImage(Assets.Resolve(page.Image), bar + new Vector2(x + (width - ImageSize) / 2, top), new Vector2(ImageSize));

            ctx.PushClip(bar + new Vector2(x, 0), new Vector2(width, BottomHeight));
            ctx.DrawText(page.Text, bar + new Vector2(x + (width - text.X) / 2, BottomHeight - top - text.Y), isSelected ? selectedColor : TextColor, FontSize);
            ctx.PopClip();
        }
    }
}
