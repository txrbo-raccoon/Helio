using System.Collections;
using System.Collections.Specialized;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum FlowDirection
{
    /// <summary>
    /// Rows, filled left to right
    /// </summary>
    LeftToRight,

    /// <summary>
    /// Columns, filled top to bottom
    /// </summary>
    TopDown
}

/// <summary>
/// Base for panels that place their children themselves: child Position, Anchor and Dock are ignored
/// </summary>
public abstract class LayoutPanel : Panel
{
    /// <summary>
    /// Empty space inside the edges
    /// </summary>
    public float Padding { get; set; }

    /// <summary>
    /// Sizes the panel to its children: a wrapping <see cref="FlowPanel"/> and a <see cref="GridPanel"/> keep their width
    /// and take the height they need, a non-wrapping <see cref="FlowPanel"/> takes both
    /// </summary>
    public bool AutoSize { get; set; }

    protected IEnumerable<Control> VisibleChildren => Children.Where(child => child.IsVisible);

    private IEnumerable? _itemsSource;
    private Func<object, Control>? _itemTemplate;
    private readonly List<Control> _generated = [];

    /// <summary>
    /// Items shown through <see cref="ItemTemplate"/>: one child per item, after the panel's own children, made again when
    /// the collection raises CollectionChanged. In layouts: <c>ItemsSource="{Binding ...}"</c> with an <c>x:ItemTemplate</c> child.
    /// </summary>
    public IEnumerable? ItemsSource
    {
        get => _itemsSource;
        set
        {
            if (_itemsSource is INotifyCollectionChanged old)
                old.CollectionChanged -= OnItemsChanged;

            _itemsSource = value;
            if (value is INotifyCollectionChanged notify)
                notify.CollectionChanged += OnItemsChanged;

            Generate();
        }
    }

    /// <summary>
    /// Makes the control for an item; the panel sets its <see cref="Control.DataItem"/>
    /// </summary>
    public Func<object, Control>? ItemTemplate
    {
        get => _itemTemplate;
        set
        {
            _itemTemplate = value;
            Generate();
        }
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Generate();

    // shortcut: remakes every item's control on any change; reuse controls per item if long lists get slow
    private void Generate()
    {
        foreach (var control in _generated)
            Remove(control);
        _generated.Clear();

        if (_itemsSource is null || _itemTemplate is null)
            return;

        foreach (var item in _itemsSource)
        {
            if (item is null)
                continue;

            var control = _itemTemplate(item);
            control.DataItem = item;
            Add(control);
            _generated.Add(control);
        }
    }

    /// <summary>
    /// Sets each child's position, and size where the layout decides it; returns the size the children need, padding included
    /// </summary>
    protected abstract Vector2 Arrange();

    /// <summary>
    /// Size <see cref="AutoSize"/> gives the panel for the children's extent
    /// </summary>
    protected virtual Vector2 AutoSizeFor(Vector2 content) => new(Size.X, content.Y);

    // children measure themselves first, so auto-sized ones are placed by their real size
    protected internal override void OnLayout(ITextMeasurer text)
    {
        base.OnLayout(text);
        ArrangeAndSize();
    }

    // no anchoring: the layout places the children again
    protected internal override void OnResize(Vector2 oldSize) => ArrangeAndSize();

    private void ArrangeAndSize()
    {
        var content = Arrange();
        // a new size arranges again through OnResize, once
        if (AutoSize)
            Size = AutoSizeFor(content);
    }
}

/// <summary>
/// Children one after another, in rows or columns, wrapping to the next one when they don't fit (WinForms FlowLayoutPanel).
/// With <see cref="WrapContents"/> off it is a single horizontal or vertical stack.
/// </summary>
public class FlowPanel : LayoutPanel
{
    public FlowDirection FlowDirection { get; set; }

    public bool WrapContents { get; set; } = true;

    /// <summary>
    /// Gap between children and between lines
    /// </summary>
    public float Spacing { get; set; } = 4;

    protected override Vector2 Arrange()
    {
        bool rows = FlowDirection == FlowDirection.LeftToRight;
        float limit = (rows ? Size.X : Size.Y) - Padding;
        float along = Padding, across = Padding, line = 0, longest = 0;

        foreach (var child in VisibleChildren)
        {
            // the margin is part of the slot a child takes
            float margin = child.Margin;
            float length = (rows ? child.Size.X : child.Size.Y) + 2 * margin;
            float thickness = (rows ? child.Size.Y : child.Size.X) + 2 * margin;

            // a child that doesn't fit starts a new line, unless it's alone on it
            if (WrapContents && along > Padding && along + length > limit)
            {
                along = Padding;
                across += line + Spacing;
                line = 0;
            }

            child.Position = (rows ? new Vector2(along, across) : new Vector2(across, along)) + new Vector2(margin);
            along += length + Spacing;
            longest = MathF.Max(longest, along - Spacing);
            line = MathF.Max(line, thickness);
        }

        float alongEnd = longest + Padding, acrossEnd = across + line + Padding;
        return rows ? new Vector2(alongEnd, acrossEnd) : new Vector2(acrossEnd, alongEnd);
    }

    protected override Vector2 AutoSizeFor(Vector2 content)
    {
        if (!WrapContents)
            return content;

        // wrapping keeps the length lines wrap at and grows across them
        return FlowDirection == FlowDirection.LeftToRight ? new Vector2(Size.X, content.Y) : new Vector2(content.X, Size.Y);
    }
}

/// <summary>
/// Children in a grid of columns, filled row by row in child order: equal columns, or the widths of <see cref="ColumnWidths"/>.
/// Each child is stretched to its column's width; a row is as tall as its tallest child.
/// </summary>
// shortcut: no row or column spans; add them when forms need a field across columns
public class GridPanel : LayoutPanel
{
    public int Columns { get; set; } = 2;

    /// <summary>
    /// Comma-separated column widths, which also set the column count: a number is fixed, "*" or "2*" share the rest by weight.
    /// "110, *" gives a label column and a stretching field column. Empty uses <see cref="Columns"/> equal columns.
    /// </summary>
    public string ColumnWidths { get; set; } = "";

    // left edge and width of each column; unreadable entries count as "*"
    private List<(float X, float Width)> Layout()
    {
        var parts = ColumnWidths.Length > 0 ? ColumnWidths.Split(',').Select(x => x.Trim()).ToArray() : Enumerable.Repeat("*", Math.Max(Columns, 1)).ToArray();
        var fixedWidths = parts.Select(x => float.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w) ? w : (float?)null).ToArray();
        var weights = parts.Select((x, i) => fixedWidths[i] is null ? (float.TryParse(x.TrimEnd('*'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var weight) ? weight : 1) : 0).ToArray();

        float free = Size.X - 2 * Padding - (parts.Length - 1) * ColumnSpacing - fixedWidths.Sum(x => x ?? 0);
        float total = weights.Sum();
        var columns = new List<(float, float)>();
        float x = Padding;
        for (int i = 0; i < parts.Length; i++)
        {
            float width = MathF.Max(fixedWidths[i] ?? (total > 0 ? free * weights[i] / total : 0), 0);
            columns.Add((x, width));
            x += width + ColumnSpacing;
        }

        return columns;
    }
    public float ColumnSpacing { get; set; } = 4;
    public float RowSpacing { get; set; } = 4;

    protected override Vector2 Arrange()
    {
        var columns = Layout();
        float y = Padding;
        bool any = false;

        foreach (var row in VisibleChildren.Chunk(columns.Count))
        {
            float height = 0;
            for (int column = 0; column < row.Length; column++)
            {
                var child = row[column];
                float margin = child.Margin;
                var (x, width) = columns[column];
                child.Position = new Vector2(x + margin, y + margin);
                child.Size = new Vector2(MathF.Max(width - 2 * margin, 0), child.Size.Y);
                height = MathF.Max(height, child.Size.Y + 2 * margin);
            }

            y += height + RowSpacing;
            any = true;
        }

        return new Vector2(Size.X, (any ? y - RowSpacing : y) + Padding);
    }
}
