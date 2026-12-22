using System.Collections;
using System.Collections.Specialized;
using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum DataGridSelectionMode
{
    /// <summary>
    /// The current row is highlighted, with a frame on the current cell while focused
    /// </summary>
    FullRow,

    /// <summary>
    /// Only the current cell is highlighted
    /// </summary>
    Cell
}

public sealed class DataGridCellEventArgs(object item, DataGridColumn column) : EventArgs
{
    public object Item { get; } = item;
    public DataGridColumn Column { get; } = column;
}

/// <summary>
/// Table of <see cref="ItemsSource"/> rows and <see cref="Columns"/>, with a fixed header, sorting by header click, column resizing
/// by dragging header edges, both scrollbars and in-place editing. Only visible rows are read and drawn, so large lists stay fast.
/// Keys: arrows, PageUp/PageDown, Home/End move the current cell, Enter moves down, F2 or typing edits, Space toggles a check cell.
/// While editing, Enter and Tab commit and move, Escape cancels.
/// </summary>
// shortcut: single selection only, no frozen columns; add them when ERP forms need them
[LayoutContent(nameof(Columns))]
public class DataGrid : Panel
{
    protected internal override bool? PansOnTouch => true;

    protected override bool IsTabStopByDefault => true;
    protected internal override bool AcceptsEnter => true;

    private const float ResizeGrip = 4;

    public List<DataGridColumn> Columns { get; } = [];

    private IList? _items;

    /// <summary>
    /// Row items, e.g. a List&lt;Product&gt; or an ObservableCollection. Added or removed items show on the next frame;
    /// a sorted grid sorts again when the count changes or the collection raises CollectionChanged.
    /// </summary>
    public IList? ItemsSource
    {
        get => _items;
        set
        {
            EndEdit(false);
            if (_items is INotifyCollectionChanged old)
                old.CollectionChanged -= OnCollectionChanged;

            _items = value;
            _order = null;
            _follow = true;

            if (value is INotifyCollectionChanged notify)
                notify.CollectionChanged += OnCollectionChanged;
        }
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _order = null;
        _follow = true;
    }

    public bool ReadOnly { get; set; }
    public DataGridSelectionMode SelectionMode { get; set; }
    private float? _rowHeight;
    public float RowHeight { get => _rowHeight ?? Styled(nameof(RowHeight), 24f); set => _rowHeight = value; }
    private float? _headerHeight;
    public float HeaderHeight { get => _headerHeight ?? Styled(nameof(HeaderHeight), 26f); set => _headerHeight = value; }

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }
    private Color? _selectionColor;
    public Color SelectionColor { get => _selectionColor ?? Styled(nameof(SelectionColor), Color.Empty); set => _selectionColor = value; }
    private Color? _selectedTextColor;
    public Color SelectedTextColor { get => _selectedTextColor ?? Styled(nameof(SelectedTextColor), Color.Empty); set => _selectedTextColor = value; }
    private Color? _headerColor;
    public Color HeaderColor { get => _headerColor ?? Styled(nameof(HeaderColor), Color.Empty); set => _headerColor = value; }
    private Color? _gridLineColor;
    public Color GridLineColor { get => _gridLineColor ?? Styled(nameof(GridLineColor), Color.Empty); set => _gridLineColor = value; }

    private readonly ScrollState _scroll = new();

    // display row to source index while sorted or filtered, built for the source count below
    private int[]? _order;
    private int _orderCount;

    private Func<object, bool>? _filter;

    /// <summary>
    /// Rows to show; null shows every item. Bind it to a view model property, or set it again (or call <see cref="Refresh"/>) when its answer changes.
    /// </summary>
    public Func<object, bool>? Filter
    {
        get => _filter;
        set
        {
            _filter = value;
            Refresh();
        }
    }

    private string _filterText = "";

    /// <summary>
    /// Shows only rows where some column's text contains it, ignoring case; empty shows every row. Combines with <see cref="Filter"/>.
    /// </summary>
    public string FilterText
    {
        get => _filterText;
        set
        {
            _filterText = value ?? "";
            Refresh();
        }
    }

    /// <summary>
    /// Filters and sorts again, e.g. after items were edited in ways the filter or sort depends on
    /// </summary>
    public void Refresh()
    {
        _order = null;
        _follow = true;
    }

    private int _currentRow = -1;
    // the current row follows this item when the rows change, found lazily so bulk adds stay linear
    private object? _currentItem;
    private bool _follow;
    private int _currentColumn;

    private Control? _editor;
    private object? _editItem;
    private DataGridColumn? _editColumn;

    private (int Column, float StartX, float StartWidth)? _resize;

    public DataGridColumn? SortColumn { get; private set; }
    public bool SortDescending { get; private set; }

    /// <summary>
    /// Raised when the current cell moves
    /// </summary>
    public event EventHandler? SelectionChanged;

    /// <summary>
    /// Raised after an edit or toggle wrote a different value to an item
    /// </summary>
    public event EventHandler<DataGridCellEventArgs>? CellValueChanged;

    /// <summary>
    /// Rows shown: the items that pass the filters
    /// </summary>
    public int RowCount
    {
        get
        {
            // also settles the current row, so a filter change shows in the selection as soon as anyone looks
            EnsureOrder();
            return _order?.Length ?? _items?.Count ?? 0;
        }
    }

    /// <summary>
    /// Display row of the current cell, -1 when there is none
    /// </summary>
    public int CurrentRow
    {
        get
        {
            EnsureOrder();
            return Math.Min(_currentRow, RowCount - 1);
        }
    }

    public int CurrentColumn => Math.Clamp(_currentColumn, 0, Math.Max(Columns.Count - 1, 0));

    /// <summary>
    /// Item of the current row. Setting it selects that item's row, keeping the column; null or an item not shown clears it.
    /// </summary>
    public object? SelectedItem
    {
        get => CurrentRow >= 0 ? ItemAt(CurrentRow) : null;
        set
        {
            EnsureOrder();
            int row = value is null ? -1 : RowOf(value);
            if (row >= 0)
            {
                SelectCell(row, CurrentColumn);
                return;
            }

            if (_currentRow < 0)
                return;

            EndEdit(true);
            _currentRow = -1;
            _currentItem = null;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsEditing => _editor is not null;

    /// <summary>
    /// Item shown at a display row, which differs from its index in <see cref="ItemsSource"/> while sorted
    /// </summary>
    public object ItemAt(int row)
    {
        BuildView();
        return _items![_order is { } order ? order[row] : row]!;
    }

    /// <summary>
    /// Moves the current cell and scrolls it into view
    /// </summary>
    public void SelectCell(int row, int column)
    {
        EnsureOrder();
        row = RowCount == 0 ? -1 : Math.Clamp(row, 0, RowCount - 1);
        column = Math.Clamp(column, 0, Math.Max(Columns.Count - 1, 0));
        if (row == CurrentRow && column == CurrentColumn)
            return;

        EndEdit(true);
        _currentRow = row;
        _currentItem = row >= 0 ? ItemAt(row) : null;
        _currentColumn = column;
        if (row >= 0)
            ScrollToCell(row, column);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Sorts the rows by a column's values without touching <see cref="ItemsSource"/>; the current item stays current
    /// </summary>
    public void Sort(DataGridColumn column, bool descending = false)
    {
        EndEdit(true);
        var current = SelectedItem;
        SortColumn = column;
        SortDescending = descending;
        _order = null;
        EnsureOrder();

        if (current is not null)
            _currentRow = RowOf(current);
    }

    private int RowOf(object item)
    {
        for (int row = 0; row < RowCount; row++)
        {
            if (ReferenceEquals(ItemAt(row), item))
                return row;
        }

        return -1;
    }

    // after the rows changed: the current item stays current where it moved, and a removed one leaves no current row
    private void Follow()
    {
        int row = _currentItem is null ? -1 : RowOf(_currentItem);
        if (row == _currentRow)
            return;

        if (row < 0)
        {
            EndEdit(false);
            _currentItem = null;
        }

        _currentRow = row;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    // called first by draws, input and current-row reads: sorts again after rows changed and moves the current row with its item
    private void EnsureOrder()
    {
        BuildView();
        if (_follow)
        {
            _follow = false;
            Follow();
        }
    }

    // shortcut: rebuilds the whole view on any change; keep it incremental if filtered grids of 100k rows feel slow on edits
    private void BuildView()
    {
        bool filtered = _filter is not null || _filterText.Length > 0;
        if (_items is null || (SortColumn is null && !filtered))
        {
            _order = null;
            return;
        }

        if (_order is not null && _orderCount == _items.Count)
            return;

        var rows = new List<int>(_items.Count);
        for (int i = 0; i < _items.Count; i++)
        {
            if (!filtered || Matches(_items[i]!))
                rows.Add(i);
        }

        if (SortColumn is { } column)
        {
            var keys = new object?[_items.Count];
            foreach (int i in rows)
                keys[i] = column.Value?.Invoke(_items[i]!);

            // ties keep source order, so sorting by one column after another works as expected
            int sign = SortDescending ? -1 : 1;
            rows.Sort((a, b) => column.Compare(keys[a], keys[b]) is var c and not 0 ? sign * c : a.CompareTo(b));
        }

        _order = rows.ToArray();
        _orderCount = _items.Count;
    }

    private bool Matches(object item) =>
        (_filter?.Invoke(item) ?? true)
        && (_filterText.Length == 0 || Columns.Exists(column => column.FormatValue(column.Value?.Invoke(item)).Contains(_filterText, StringComparison.CurrentCultureIgnoreCase)));

    private float ColumnLeft(int column)
    {
        float x = 0;
        for (int i = 0; i < column; i++)
            x += Columns[i].Width;
        return x;
    }

    private Vector2 Content => new(ColumnLeft(Columns.Count), RowCount * RowHeight);
    private Vector2 BodyPosition => AbsolutePosition + new Vector2(0, HeaderHeight);
    private Vector2 BodySize => Vector2.Max(Size - new Vector2(0, HeaderHeight), Vector2.Zero);
    private Vector2 Client => ScrollState.Client(Content, BodySize);

    private int ColumnAt(float x)
    {
        float left = 0;
        for (int i = 0; i < Columns.Count; i++)
        {
            left += Columns[i].Width;
            if (x < left)
                return i;
        }

        return -1;
    }

    private void ScrollToCell(int row, int column)
    {
        _scroll.ScrollIntoView(1, row * RowHeight, (row + 1) * RowHeight, Content, BodySize);
        if (column < Columns.Count)
            _scroll.ScrollIntoView(0, ColumnLeft(column), ColumnLeft(column + 1), Content, BodySize);
    }

    private bool CanEdit(int column) => !ReadOnly && column < Columns.Count && !Columns[column].IsReadOnly;

    /// <summary>
    /// Starts editing the current cell; false when it is read-only or its column has no editor
    /// </summary>
    public bool BeginEdit()
    {
        EnsureOrder();
        if (_editor is not null)
            return true;

        int row = CurrentRow, column = CurrentColumn;
        if (row < 0 || !CanEdit(column))
            return false;

        var item = ItemAt(row);
        var col = Columns[column];
        if (col.CreateEditor(col.Value?.Invoke(item)) is not { } editor)
            return false;

        ScrollToCell(row, column);
        editor.TabStop = false;
        _editor = editor;
        _editItem = item;
        _editColumn = col;
        Add(editor);
        PlaceEditor();
        (Root as Window)?.Focus(editor);

        if (editor is ComboBox combo)
        {
            combo.SelectionChanged += (_, _) => EndEdit(true);
            combo.Open();
        }

        return true;
    }

    /// <summary>
    /// Ends editing, writing the editor's value back when <paramref name="commit"/> is true
    /// </summary>
    public void EndEdit(bool commit = true)
    {
        if (_editor is not { } editor)
            return;

        _editor = null;
        (editor as ComboBox)?.Close();

        if (commit && _editColumn is { SetValue: { } setValue } column)
        {
            var old = column.Value?.Invoke(_editItem!);
            var value = column.ReadEditor(editor, old);
            if (!Equals(old, value))
            {
                setValue(_editItem!, value);
                CellValueChanged?.Invoke(this, new DataGridCellEventArgs(_editItem!, column));
            }
        }

        bool hadFocus = editor.IsFocused;
        Remove(editor);
        if (hadFocus)
            (Root as Window)?.Focus(this);
    }

    private void Toggle(int row, int column)
    {
        if (!CanEdit(column) || Columns[column] is not DataGridCheckColumn check)
            return;

        var item = ItemAt(row);
        check.SetValue!(item, check.Value?.Invoke(item) is not true);
        CellValueChanged?.Invoke(this, new DataGridCellEventArgs(item, check));
    }

    private void PlaceEditor()
    {
        if (_editor is null)
            return;

        int row = CurrentRow, column = CurrentColumn;
        _editor.Position = new Vector2(ColumnLeft(column) - _scroll.Offset.X, HeaderHeight + row * RowHeight - _scroll.Offset.Y);
        _editor.Size = new Vector2(Columns[column].Width, RowHeight);
    }

    // looks focused while its editor has the focus
    protected internal override bool HasPseudoClass(string name) => name == "focused" ? IsFocused || IsEditing : base.HasPseudoClass(name);

    // the editor never covers the header, even when its row is scrolled under it
    public override Control? HitTest(Vector2 point)
    {
        var hit = base.HitTest(point);
        return hit is not null && point.Y < AbsolutePosition.Y + HeaderHeight ? this : hit;
    }

    protected internal override void OnDescendantLostFocus()
    {
        // a combo editor keeps "focused" while its dropdown has the focus
        if (_editor is { } editor && !editor.HasPseudoClass("focused"))
            EndEdit(true);
    }

    protected internal override bool OnDescendantKeyDown(Key key)
    {
        if (_editor is null || Root is not Window window || (window.Modifiers & ~KeyModifiers.Shift) != 0)
            return false;

        switch (key)
        {
            case Key.Escape:
                EndEdit(false);
                return true;
            case Key.Enter when _editor is not TextBox { Multiline: true }:
                EndEdit(true);
                SelectCell(CurrentRow + 1, CurrentColumn);
                return true;
            case Key.Tab:
                EndEdit(true);
                MoveByTab(!window.Modifiers.HasFlag(KeyModifiers.Shift));
                return true;
            default:
                return false;
        }
    }

    // next cell, wrapping to the next row
    private void MoveByTab(bool forward)
    {
        int row = CurrentRow, column = CurrentColumn + (forward ? 1 : -1);
        if (column >= Columns.Count && row < RowCount - 1)
            (row, column) = (row + 1, 0);
        else if (column < 0 && row > 0)
            (row, column) = (row - 1, Columns.Count - 1);

        SelectCell(row, column);
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        EnsureOrder();
        _scroll.Clamp(Content, BodySize);
        PlaceEditor();
        base.OnLayout(text);
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        EnsureOrder();
        var pos = AbsolutePosition;
        var content = Content;
        var body = BodyPosition;
        var bodySize = BodySize;
        _scroll.Clamp(content, bodySize);
        PlaceEditor();
        var client = ScrollState.Client(content, bodySize);
        var offset = _scroll.Offset;
        int fontSize = FontSize;
        var textColor = TextColor;
        var lineColor = GridLineColor;

        ctx.FillRect(pos, Size, BackgroundColor);

        // header, scrolled horizontally with the body
        ctx.PushClip(pos, new Vector2(client.X, HeaderHeight));
        ctx.FillRect(pos, new Vector2(Size.X, HeaderHeight), HeaderColor);
        float x = pos.X - offset.X;
        foreach (var column in Columns)
        {
            var cell = new Vector2(x, pos.Y);
            bool sorted = column == SortColumn;
            var textSize = new Vector2(MathF.Max(column.Width - (sorted ? 12 : 0), 0), HeaderHeight);
            DataGridColumn.DrawText(ctx, column.Header, cell, textSize, textColor, fontSize, column.AlignRight);
            if (sorted)
                Shapes.FillArrow(ctx, new Vector2(x + column.Width - 8, pos.Y + HeaderHeight / 2), !SortDescending, textColor);
            ctx.FillRect(new Vector2(x + column.Width - 1, pos.Y), new Vector2(1, HeaderHeight), lineColor);
            x += column.Width;
        }
        ctx.PopClip();
        ctx.FillRect(pos + new Vector2(0, HeaderHeight - 1), new Vector2(Size.X, 1), lineColor);

        ctx.PushClip(body, bodySize);
        _scroll.Draw(ctx, body, bodySize, content, Styled("ScrollbarTrackColor", Color.Empty), Styled("ScrollbarThumbColor", Color.Empty));
        ctx.PushClip(body, client);

        int first = (int)(offset.Y / RowHeight);
        int last = Math.Min(RowCount - 1, (int)((offset.Y + client.Y) / RowHeight));
        int current = CurrentRow, currentColumn = CurrentColumn;
        bool focused = HasPseudoClass("focused");

        for (int row = first; row <= last; row++)
        {
            var item = ItemAt(row);
            float y = body.Y + row * RowHeight - offset.Y;
            bool isCurrent = row == current;

            if (isCurrent && SelectionMode == DataGridSelectionMode.FullRow)
                ctx.FillRect(new Vector2(body.X - offset.X, y), new Vector2(content.X, RowHeight), SelectionColor);

            x = body.X - offset.X;
            for (int c = 0; c < Columns.Count; c++)
            {
                var column = Columns[c];
                // only columns in view
                if (x + column.Width > body.X && x < body.X + client.X)
                {
                    var cell = new Vector2(x, y);
                    var size = new Vector2(column.Width, RowHeight);
                    bool selected = isCurrent && (SelectionMode == DataGridSelectionMode.FullRow || c == currentColumn);
                    if (selected && SelectionMode == DataGridSelectionMode.Cell)
                        ctx.FillRect(cell, size, SelectionColor);

                    column.DrawCell(ctx, column.Value?.Invoke(item), cell, size, selected ? SelectedTextColor : textColor, fontSize);
                }

                x += column.Width;
            }

            ctx.FillRect(new Vector2(body.X - offset.X, y + RowHeight - 1), new Vector2(content.X, 1), lineColor);
        }

        x = body.X - offset.X;
        foreach (var column in Columns)
        {
            x += column.Width;
            ctx.FillRect(new Vector2(x - 1, body.Y), new Vector2(1, MathF.Min(client.Y, content.Y - offset.Y)), lineColor);
        }

        if (focused && !IsEditing && current >= 0 && SelectionMode == DataGridSelectionMode.FullRow && Columns.Count > 0)
        {
            var cell = new Vector2(body.X + ColumnLeft(currentColumn) - offset.X, body.Y + current * RowHeight - offset.Y);
            ctx.DrawRect(cell, new Vector2(Columns[currentColumn].Width - 1, RowHeight - 1), SelectedTextColor);
        }

        _editor?.Draw(ctx);

        ctx.PopClip();
        ctx.PopClip();
        ctx.DrawRect(pos, Size, BorderColor);
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        EnsureOrder();
        if (_scroll.MouseDown(position, BodyPosition, BodySize, Content) || button != MouseButton.Left)
            return;

        var local = position - AbsolutePosition;
        var client = Client;
        if (local.X >= client.X)
            return;

        float x = local.X + _scroll.Offset.X;
        if (local.Y < HeaderHeight)
        {
            if (EdgeAt(position) is { } edge)
            {
                _resize = (edge, position.X, Columns[edge].Width);
                return;
            }

            if (ColumnAt(x) is >= 0 and var sortBy && Columns[sortBy].CanSort)
                Sort(Columns[sortBy], Columns[sortBy] == SortColumn && !SortDescending);
            return;
        }

        int row = (int)MathF.Floor((local.Y - HeaderHeight + _scroll.Offset.Y) / RowHeight);
        int column = ColumnAt(x);
        if (local.Y - HeaderHeight >= client.Y || row >= RowCount || column < 0)
            return;

        bool wasCurrent = row == CurrentRow && column == CurrentColumn;
        SelectCell(row, column);

        if (Columns[column] is DataGridCheckColumn)
            Toggle(row, column);
        else if (wasCurrent)
            BeginEdit();
    }

    // the column whose right header edge is within the grip of the point
    private int? EdgeAt(Vector2 position)
    {
        var local = position - AbsolutePosition;
        if (local.Y < 0 || local.Y >= HeaderHeight)
            return null;

        float x = local.X + _scroll.Offset.X;
        for (int i = 0; i < Columns.Count; i++)
        {
            if (Columns[i].CanResize && MathF.Abs(x - ColumnLeft(i + 1)) <= ResizeGrip)
                return i;
        }

        return null;
    }

    protected internal override CursorShape CursorAt(Vector2 point) => _resize is not null || EdgeAt(point) is not null ? CursorShape.SizeWE : CursorShape.Default;

    protected internal override void OnMouseMove(Vector2 position)
    {
        if (_resize is var (column, startX, startWidth))
            Columns[column].Width = MathF.Max(Columns[column].MinWidth, startWidth + position.X - startX);
        else
            _scroll.MouseMove(position, BodyPosition, BodySize, Content);
    }

    protected internal override void OnMouseUp(Vector2 position, MouseButton button)
    {
        _resize = null;
        _scroll.MouseUp();
    }

    protected internal override bool OnMouseWheel(Vector2 delta)
    {
        EnsureOrder();
        bool moved = _scroll.Wheel(delta, Content, BodySize);
        PlaceEditor();
        return moved;
    }

    protected internal override void OnKeyDown(Key key)
    {
        EnsureOrder();
        if (RowCount == 0 || Columns.Count == 0)
            return;

        int row = CurrentRow, column = CurrentColumn;
        int page = Math.Max(1, (int)(Client.Y / RowHeight));
        switch (key)
        {
            case Key.Up: row--; break;
            case Key.Down or Key.Enter: row++; break;
            case Key.PageUp: row -= page; break;
            case Key.PageDown: row += page; break;
            case Key.Home: row = 0; break;
            case Key.End: row = RowCount - 1; break;
            case Key.Left: column--; break;
            case Key.Right: column++; break;
            case Key.F2:
                BeginEdit();
                return;
            case Key.Space:
                if (row >= 0)
                    Toggle(row, column);
                return;
            default:
                return;
        }

        SelectCell(Math.Max(row, 0), column);
    }

    // typing on a cell starts editing it with the typed text
    protected internal override void OnTextInput(string text)
    {
        if (Columns.Count == 0 || Columns[CurrentColumn] is DataGridCheckColumn || !BeginEdit() || _editor is not TextBox box)
            return;

        box.SelectAll();
        box.OnTextInput(text);
    }
}
