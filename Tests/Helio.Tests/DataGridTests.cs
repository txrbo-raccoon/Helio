using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class DataGridTests
{
    private sealed class Product(string name, int quantity, bool active = false, string category = "")
    {
        public string Name { get; set; } = name;
        public int Quantity { get; set; } = quantity;
        public bool Active { get; set; } = active;
        public string Category { get; set; } = category;
    }

    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };
    private readonly List<Product> _products = [new("Café", 3), new("Agua", 10), new("Tostada", 1, true)];
    private readonly DataGrid _grid;

    // header 26, rows 24: 4 visible rows; columns 100 + 60 + 50 + 80 at x 0, 100, 160, 210
    public DataGridTests()
    {
        _grid = new DataGrid { Size = new(300, 122), ItemsSource = _products };
        _grid.Columns.Add(new DataGridTextColumn { Header = "Name" }.Bind<Product>(p => p.Name, (p, v) => p.Name = (string)v!));
        _grid.Columns.Add(new DataGridNumberColumn { Header = "Qty", Width = 60, Culture = "en-US" }.Bind<Product>(p => p.Quantity, (p, v) => p.Quantity = (int)v!));
        _grid.Columns.Add(new DataGridCheckColumn { Header = "On", Width = 50 }.Bind<Product>(p => p.Active, (p, v) => p.Active = (bool)v!));
        var category = new DataGridComboColumn { Header = "Category", Width = 80 };
        category.Items.AddRange(["Drinks", "Food"]);
        _grid.Columns.Add(category.Bind<Product>(p => p.Category, (p, v) => p.Category = (string)v!));
        _window.Add(_grid);
        _window.Focus(_grid);
    }

    private static Vector2 Cell(int row, float x) => new(x, 26 + row * 24 + 12);

    private void Click(Vector2 point)
    {
        _window.HandleMouseDown(point, MouseButton.Left);
        _window.HandleMouseUp(point, MouseButton.Left);
    }

    private void Type(string text)
    {
        foreach (var c in text)
            _window.HandleTextInput(c.ToString());
    }

    [Fact]
    public void LargeSources_DrawOnlyVisibleRows_AndSortQuickly()
    {
        var many = Enumerable.Range(0, 100_000).Select(i => new Product("P" + i, i % 1000)).ToList();
        _grid.ItemsSource = many;
        var ctx = new FakeRenderContext();
        _window.Draw(ctx);

        // 4 headers plus 3 text columns (the check column draws no text) for the 5 rows partly in view
        Assert.True(ctx.Texts.Count <= 4 + 5 * 3, $"{ctx.Texts.Count} texts drawn");

        _grid.Sort(_grid.Columns[1], descending: true);
        Assert.Equal(999, ((Product)_grid.ItemAt(0)).Quantity);
        Assert.Equal("P0", many[0].Name); // the source keeps its order
    }

    [Fact]
    public void HeaderClick_SortsAndToggles_KeepingTheCurrentItem()
    {
        _grid.SelectCell(0, 0); // Café
        Click(new(50, 13));
        Assert.Equal(["Agua", "Café", "Tostada"], Enumerable.Range(0, 3).Select(r => ((Product)_grid.ItemAt(r)).Name));
        Assert.Same(_products[0], _grid.SelectedItem);
        Assert.Equal(1, _grid.CurrentRow);

        Click(new(50, 13));
        Assert.True(_grid.SortDescending);
        Assert.Equal("Tostada", ((Product)_grid.ItemAt(0)).Name);
        Assert.Equal("Café", _products[0].Name);

        // added rows are sorted in on the next frame
        _products.Add(new Product("Zumo", 2));
        _window.Draw(new FakeRenderContext());
        Assert.Equal("Zumo", ((Product)_grid.ItemAt(0)).Name);
    }

    [Fact]
    public void Typing_EditsTheCell_EnterCommitsAndMovesDown_EscapeCancels()
    {
        _grid.SelectCell(0, 0);
        Type("Té");
        Assert.True(_grid.IsEditing);
        Assert.Equal("Café", _products[0].Name);

        DataGridCellEventArgs? changed = null;
        _grid.CellValueChanged += (_, e) => changed = e;
        _window.HandleKeyDown(Key.Enter);
        Assert.Equal("Té", _products[0].Name);
        Assert.Same(_products[0], changed?.Item);
        Assert.False(_grid.IsEditing);
        Assert.Equal(1, _grid.CurrentRow);
        Assert.Same(_grid, _window.Focused);

        _window.HandleKeyDown(Key.F2);
        Type("x");
        _window.HandleKeyDown(Key.Escape);
        Assert.Equal("Agua", _products[1].Name);
        Assert.Same(_grid, _window.Focused);
    }

    [Fact]
    public void NumberCells_KeepTheirType_AndTabMovesAcrossThenToTheNextRow()
    {
        _grid.SelectCell(0, 1);
        Type("12");
        _window.HandleKeyDown(Key.Tab);
        Assert.Equal(12, _products[0].Quantity);
        Assert.Equal((0, 2), (_grid.CurrentRow, _grid.CurrentColumn));

        _grid.SelectCell(0, 3);
        _grid.BeginEdit();
        _window.HandleKeyDown(Key.Escape); // closes the dropdown
        _window.HandleKeyDown(Key.Tab);
        Assert.Equal((1, 0), (_grid.CurrentRow, _grid.CurrentColumn));
    }

    [Fact]
    public void CheckCells_ToggleOnClickAndSpace_UnlessReadOnly()
    {
        Click(Cell(0, 185));
        Assert.True(_products[0].Active);

        _window.HandleKeyDown(Key.Space);
        Assert.False(_products[0].Active);

        _grid.ReadOnly = true;
        Click(Cell(1, 185));
        Assert.False(_products[1].Active);
        Assert.False(_grid.BeginEdit());
    }

    [Fact]
    public void ComboCells_OpenOnSecondClick_AndCommitThePick()
    {
        Click(Cell(1, 250));
        Assert.False(_grid.IsEditing);

        Click(Cell(1, 250));
        var combo = Assert.IsType<ComboBox>(_grid.Children.Single());
        Assert.True(combo.IsDroppedDown);

        // the dropdown list shows below the cell: rows of 22
        Click(new(250, 26 + 2 * 24 + 22 + 11));
        Assert.Equal("Food", _products[1].Category);
        Assert.False(_grid.IsEditing);
        Assert.Empty(_grid.Children);
        Assert.Same(_grid, _window.Focused);
    }

    [Fact]
    public void ClickingElsewhere_CommitsTheEdit()
    {
        var other = new TextBox { Position = new(0, 200), Size = new(100, 26) };
        _window.Add(other);
        _grid.SelectCell(2, 0);
        Type("Pan");

        Click(new(10, 210));
        Assert.Equal("Pan", _products[2].Name);
        Assert.Same(other, _window.Focused);
    }

    [Fact]
    public void DraggingAHeaderEdge_ResizesTheColumn()
    {
        _window.HandleMouseDown(new(100, 13), MouseButton.Left);
        _window.HandleMouseMove(new(140, 13));
        _window.HandleMouseUp(new(140, 13), MouseButton.Left);
        Assert.Equal(140, _grid.Columns[0].Width);
        Assert.Null(_grid.SortColumn);

        _window.HandleMouseDown(new(140, 13), MouseButton.Left);
        _window.HandleMouseMove(new(0, 13));
        Assert.Equal(_grid.Columns[0].MinWidth, _grid.Columns[0].Width);
    }

    [Fact]
    public void Keys_MoveTheCurrentCell_AndScrollItIntoView()
    {
        _grid.ItemsSource = Enumerable.Range(0, 50).Select(i => new Product("P" + i, i)).ToList();
        _window.HandleKeyDown(Key.Down);
        Assert.Equal(0, _grid.CurrentRow);

        _window.HandleKeyDown(Key.End);
        _window.HandleKeyDown(Key.Right);
        Assert.Equal((49, 1), (_grid.CurrentRow, _grid.CurrentColumn));

        var ctx = new FakeRenderContext();
        _window.Draw(ctx);
        Assert.Contains(ctx.Texts, x => x.Text == "P49");
        Assert.DoesNotContain(ctx.Texts, x => x.Text == "P0");

        _window.HandleKeyDown(Key.PageUp);
        Assert.Equal(45, _grid.CurrentRow);
    }

    [Fact]
    public void ListBox_ScrollsHorizontallyToItsWidestItem()
    {
        var list = new ListBox { Position = new(0, 150), Size = new(100, 66) };
        list.Items.AddRange(["short", new string('w', 30)]);
        _window.Add(list);
        _window.Draw(new FakeRenderContext());

        _window.HandleMouseMove(new(50, 160));
        _window.HandleMouseWheel(new(3, 0));
        var ctx = new FakeRenderContext();
        _window.Draw(ctx);
        var text = ctx.Texts.Single(x => x.Text == "short");
        Assert.True(text.Position.X < 0, $"x = {text.Position.X}");
    }

    [Fact]
    public void CurrentRow_FollowsItsItem_WhenTheCollectionChanges()
    {
        var items = new System.Collections.ObjectModel.ObservableCollection<Product>([new("A", 1), new("B", 2), new("C", 3)]);
        _grid.ItemsSource = items;
        int changes = 0;
        _grid.SelectionChanged += (_, _) => changes++;
        _grid.SelectCell(1, 0);
        Assert.Equal(1, changes);

        // B moves up a row: still current, and listeners hear about the new row
        items.RemoveAt(0);
        Assert.Equal((0, "B"), (_grid.CurrentRow, ((Product)_grid.SelectedItem!).Name));
        Assert.Equal(2, changes);

        // gone: no current row rather than whatever moved into its place
        items.Remove(items[0]);
        Assert.Equal(-1, _grid.CurrentRow);
        Assert.Null(_grid.SelectedItem);
        Assert.Equal(3, changes);
    }
}
