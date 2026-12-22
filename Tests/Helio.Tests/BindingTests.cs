using Helio.Controls;
using Helio.Tests.Layouts;

namespace Helio.Tests;

public class BindingTests
{
    private readonly BindingWindow _window = new() { TextMeasurer = new FakeRenderContext() };

    [Fact]
    public void Bindings_ShowSourceValues_AndFollowChangesAlongThePath()
    {
        Assert.Equal("Ana", _window.NameBox.Text);
        Assert.Equal("3", _window.QuantityText.Text);
        Assert.Equal(3, _window.Quantity.Value);
        Assert.True(_window.Active.Checked);
        Assert.Equal(1, _window.Color.SelectedIndex);

        _window.Model.Customer!.Name = "Luis";
        Assert.Equal("Luis", _window.NameBox.Text);

        // replacing a link re-attaches the rest of the path
        var old = _window.Model.Customer;
        _window.Model.Customer = new Customer { Name = "Eva" };
        Assert.Equal("Eva", _window.NameBox.Text);
        old.Name = "ignored";
        Assert.Equal("Eva", _window.NameBox.Text);

        // a null link empties the target
        _window.Model.Customer = null;
        Assert.Equal("", _window.NameBox.Text);

        _window.Model = new OrderModel { Quantity = 7 };
        Assert.Equal("7", _window.QuantityText.Text);
        Assert.Equal("Ana", _window.NameBox.Text);
    }

    [Fact]
    public void TwoWayBindings_WriteBack_AndOneWayDoesNot()
    {
        _window.Add(new Button()); // somewhere for focus to go
        _window.Focus(_window.NameBox);
        _window.NameBox.SelectAll();
        _window.HandleTextInput("Marta");
        Assert.Equal("Marta", _window.Model.Customer!.Name);

        // NumericUpDown's decimal goes back to the int source
        _window.Quantity.Value = 12;
        Assert.Equal(12, _window.Model.Quantity);
        Assert.Equal("12", _window.QuantityText.Text);

        _window.Color.SelectedIndex = 2;
        Assert.Equal(2, _window.Model.ColorIndex);

        _window.Date.Value = new DateTime(2026, 3, 5);
        Assert.Equal(new DateTime(2026, 3, 5), _window.Model.Date);

        _window.Active.Checked = false;
        Assert.True(_window.Model.Active);
    }

    [Fact]
    public void ListBindings_FollowTheCollection()
    {
        Assert.Equal(["Manzana", "Pera"], _window.Fruits.Items);

        _window.Model.Fruits.Add("Kiwi");
        Assert.Equal(["Manzana", "Pera", "Kiwi"], _window.Fruits.Items);

        _window.Model = new OrderModel();
        _window.Model.Fruits.Clear();
        Assert.Empty(_window.Fruits.Items);
    }

    [Fact]
    public void XmlCollections_BuildMenusTreesAndGridColumns()
    {
        var file = Assert.Single(_window.Menu.Items);
        Assert.Equal(["&Guardar", "-", "Salir"], file.Items.Select(x => x.Text));
        Assert.Equal(new KeyGesture(Key.S, KeyModifiers.Control), _window.Save.Shortcut);

        _window.HandleKeyDown(Key.S, KeyModifiers.Control);
        Assert.Equal(1, _window.Saves);

        var root = Assert.Single(_window.Tree.Nodes);
        Assert.False(Assert.Single(root.Nodes).IsExpanded);
        Assert.Equal(["Rojo", "Verde", "Azul"], _window.Color.Items);

        var grid = _window.Grid;
        Assert.Same(_window.Model.Products, grid.ItemsSource);
        Assert.Equal(["Nombre", "Precio", "Cliente", "Familia"], grid.Columns.Select(x => x.Header));
        Assert.Equal(["Bebidas", "Tapas"], ((DataGridComboColumn)grid.Columns[3]).Items);

        var product = _window.Model.Products[0];
        Assert.Equal("1.50", grid.Columns[1].FormatValue(grid.Columns[1].Value!(product)));
        Assert.Null(grid.Columns[2].Value!(product)); // null link
        Assert.True(grid.Columns[2].IsReadOnly);

        grid.Columns[0].SetValue!(product, "Té");
        Assert.Equal("Té", product.Name);
    }
}
