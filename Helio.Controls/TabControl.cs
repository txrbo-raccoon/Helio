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

    // the first size comes from the TabControl, not a resize: children keep their declared layout
    protected internal override void OnResize(Vector2 oldSize)
    {
        if (oldSize != Vector2.Zero)
            base.OnResize(oldSize);
    }
}

/// <summary>
/// Row of tabs over its <see cref="TabPage"/> children; only the selected page is visible
/// </summary>
public class TabControl : Panel
{
    protected override bool IsTabStopByDefault => true;

    public const float HeaderHeight = 28;
    private const float TabPadding = 12;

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

    // children that aren't pages dock into the page area, below the headers
    protected internal override (Vector2 Position, Vector2 Size) DockArea =>
        (new Vector2(1, HeaderHeight), Vector2.Max(Size - new Vector2(2, HeaderHeight + 1), Vector2.Zero));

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
        if (local.Y < 0 || local.Y >= HeaderHeight)
            return -1;

        return _tabs.FindIndex(tab => local.X >= tab.X && local.X < tab.X + tab.Width);
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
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

    protected internal override void OnLayout(ITextMeasurer text)
    {
        _tabs.Clear();
        float x = 0;
        int index = 0;
        int selected = SelectedIndex;

        foreach (var page in Pages)
        {
            float width = text.MeasureText(page.Text, FontSize).X + 2 * TabPadding;
            _tabs.Add((x, width));
            x += width;

            page.Position = new Vector2(1, HeaderHeight);
            page.Size = Vector2.Max(Size - new Vector2(2, HeaderHeight + 1), Vector2.Zero);
            page.IsVisible = index++ == selected;
        }

        base.OnLayout(text);
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);

        var pos = AbsolutePosition;
        int selected = SelectedIndex;
        int index = 0;

        foreach (var page in Pages)
        {
            if (index >= _tabs.Count)
                break;

            var (x, width) = _tabs[index];
            bool isSelected = index++ == selected;
            // the selected tab is taller and joins the page below it
            var tabPos = pos + new Vector2(x, isSelected ? 0 : 3);
            var tabSize = new Vector2(width, HeaderHeight - (isSelected ? 0 : 3));

            ctx.FillRect(tabPos, tabSize + new Vector2(0, isSelected ? 1 : 0), isSelected ? SelectedTabColor : TabColor);
            ctx.DrawRect(tabPos, tabSize, BorderColor);

            float lineHeight = ctx.MeasureText(page.Text, FontSize).Y;
            ctx.DrawText(page.Text, tabPos + new Vector2(TabPadding, (tabSize.Y - lineHeight) / 2), TextColor, FontSize);
        }

        var contentPos = pos + new Vector2(0, HeaderHeight);
        ctx.DrawRect(contentPos, Size - new Vector2(0, HeaderHeight), BorderColor);

        // reopen the border under the selected tab
        if (selected >= 0 && selected < _tabs.Count)
            ctx.FillRect(contentPos + new Vector2(_tabs[selected].X + 1, 0), new Vector2(_tabs[selected].Width - 2, 1), SelectedTabColor);
    }
}
