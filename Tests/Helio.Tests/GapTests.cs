using System.Globalization;
using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Tests.Layouts;

namespace Helio.Tests;

// what the validation app (Samples/HelioPos) was missing: templates, formatted and converted bindings,
// bindable selections, grid filtering, typing-safe shortcuts, multi-line and aligned text, sized grid columns
public class GapTests
{
    private static GapWindow Open()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var window = new GapWindow { TextMeasurer = new FakeRenderContext() };
        window.PerformLayout();
        return window;
    }

    [Fact]
    public void ItemTemplate_MakesAControlPerItem_BoundToIt()
    {
        var window = Open();
        var buttons = window.ItemsPanel.Children.OfType<Button>().ToList();
        Assert.Equal(["Uno", "Dos", "Tres"], buttons.Select(x => x.Text));
        Assert.Equal("1.50 EUR", buttons[0].ToolTip);
        Assert.Same(window.Items[1], buttons[1].DataItem);

        // a click reaches the window's handler with the item
        window.HandleMouseDown(new(10, 10), MouseButton.Left);
        window.HandleMouseUp(new(10, 10), MouseButton.Left);
        Assert.Same(window.Items[0], Assert.Single(window.Clicked));

        // the template follows item changes and the collection
        window.Items[0].Name = "One";
        Assert.Equal("One", ((Button)window.ItemsPanel.Children[0]).Text);
        window.Items.Add(new GapItem("Cuatro", 4));
        Assert.Equal(4, window.ItemsPanel.Children.Count);
        Assert.Same(window.Items[3], window.ItemsPanel.Children[3].DataItem);
    }

    [Fact]
    public void StringFormat_AndConverters_ShapeTheText()
    {
        var window = Open();
        Assert.Equal("12.50", window.TotalLabel.Text);
        Assert.Equal("B!", window.ShoutLabel.Text);
        Assert.Equal("3 items, letter b", window.CountLabel.Text);

        window.Total = 3;
        window.Letter = "c";
        Assert.Equal("3.00", window.TotalLabel.Text);
        Assert.Equal("C!", window.ShoutLabel.Text);
        // {Binding} with no path follows every change of the root
        Assert.Equal("3 items, letter c", window.CountLabel.Text);
        Assert.Equal("#Dos", window.Grid.Columns[1].FormatValue(window.Grid.Columns[1].Value!(window.Items[1])));
    }

    [Fact]
    public void Selections_BindBothWays()
    {
        var window = Open();
        Assert.Equal(1, window.Combo.SelectedIndex);
        window.Combo.SelectedIndex = 2;
        Assert.Equal("c", window.Letter);
        window.Letter = null;
        Assert.Equal(-1, window.Combo.SelectedIndex);

        window.Current = window.Items[2];
        Assert.Equal(2, window.Grid.CurrentRow);
        window.Grid.SelectCell(0, 0);
        Assert.Same(window.Items[0], window.Current);
        window.Grid.SelectedItem = null;
        Assert.Null(window.Current);
    }

    [Fact]
    public void FilterText_ShowsRowsMatchingAnyColumn_AndDropsAHiddenSelection()
    {
        var window = Open();
        window.Current = window.Items[0];
        window.Search = "TRES";
        Assert.Equal(1, window.Grid.RowCount);
        Assert.Same(window.Items[2], window.Grid.ItemAt(0));
        Assert.Null(window.Current);

        window.Grid.Filter = item => ((GapItem)item).Price > 100;
        Assert.Equal(0, window.Grid.RowCount);
        window.Grid.Filter = null;
        window.Search = "";
        Assert.Equal(3, window.Grid.RowCount);
    }

    [Fact]
    public void ColumnWidths_MixFixedAndWeightedColumns()
    {
        var window = Open();
        var cells = window.Form.Children;
        Assert.Equal((0f, 100f), (cells[0].Position.X, cells[0].Size.X));
        Assert.Equal((100f, 100f), (cells[1].Position.X, cells[1].Size.X));
        Assert.Equal((200f, 200f), (cells[2].Position.X, cells[2].Size.X));
    }

    [Fact]
    public void LabelsAndButtons_DrawLines_AndLabelsAlign()
    {
        var window = Open();
        var ctx = new FakeRenderContext();
        window.Draw(ctx);
        // 8 px per char: "a" ends at the right edge (100), "longer" too
        Assert.Contains(ctx.Texts, x => x.Text == "a" && x.Position == new Vector2(92, 420));
        Assert.Contains(ctx.Texts, x => x.Text == "longer" && x.Position == new Vector2(52, 434));
        Assert.Equal(new Vector2(100, 40), window.Right.Size);

        var label = new Label { Text = "one\nthree", Position = new(500, 500) };
        var button = new Button { Text = "A\nBB", Position = new(600, 500), Size = new(100, 60) };
        window.Add(label);
        window.Add(button);
        ctx = new FakeRenderContext();
        window.Draw(ctx);
        Assert.Equal(new Vector2(40, 28), label.Size);
        // centered lines: 8 and 16 px wide in a 100 px button
        Assert.Contains(ctx.Texts, x => x.Text == "A" && x.Position.X == 646);
        Assert.Contains(ctx.Texts, x => x.Text == "BB" && x.Position.X == 642);
    }

    [Fact]
    public void PlainShortcuts_YieldToTextBoxes()
    {
        var window = new Window { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };
        int deletes = 0;
        var delete = new MenuItem("Eliminar") { Shortcut = new KeyGesture(Key.Delete) };
        delete.Click += (_, _) => deletes++;
        var bar = new MenuBar();
        var menu = new MenuItem("Producto");
        menu.Items.Add(delete);
        bar.Items.Add(menu);
        var box = new TextBox { Text = "abc", Position = new(0, 40), Size = new(100, 26) };
        var grid = new DataGrid { Position = new(0, 80), Size = new(100, 100) };
        window.Add(bar);
        window.Add(box);
        window.Add(grid);

        window.Focus(box);
        box.SelectAll();
        window.HandleKeyDown(Key.Delete);
        Assert.Equal((0, ""), (deletes, box.Text));

        window.Focus(grid);
        window.HandleKeyDown(Key.Delete);
        Assert.Equal(1, deletes);
    }

    [Fact]
    public void Designer_PreviewsTheTemplate_AndKeepsIt()
    {
        var xml = File.ReadAllText(Path.Combine(LayoutsDirectory(), "GapWindow.helio.xml"));
        var document = LayoutLoader.Load(xml, ControlRegistry.CreateDefault());
        var items = document.Root.Children.Single(x => x.Name == "items");

        var preview = Assert.IsType<Button>(Assert.Single(((Panel)items.Control).Children));
        Assert.Equal("{Binding Name}", preview.Text);
        Assert.Empty(items.Children);

        var written = LayoutWriter.Write(document);
        Assert.Contains("<x:ItemTemplate>", written);
        Assert.Equal(written, LayoutWriter.Write(LayoutLoader.Load(written, ControlRegistry.CreateDefault())));
    }

    private static string LayoutsDirectory([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "Layouts");
}
