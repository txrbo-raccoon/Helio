using System.Runtime.CompilerServices;
using Helio.Controls.Layout;
using HelioPos;

namespace Helio.Tests;

// the validation app (Samples/HelioPos): its view models and that the designer can open its layouts
public class PosTests
{
    private static Product Item(string name, decimal price, decimal vat = 10) => new() { Name = name, Price = price, VatRate = vat };

    [Fact]
    public void Ticket_GroupsRepeatedProducts_AndTotalsWithIncludedVat()
    {
        var ticket = new Ticket();
        var coffee = Item("Café", 1.40m);
        var tapa = Item("Croquetas", 5m);
        var changed = new List<string?>();
        ticket.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        ticket.Add(coffee);
        var line = ticket.Add(coffee);
        ticket.Add(tapa);
        Assert.Equal(2, ticket.Lines.Count);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(7.80m, ticket.Total);
        Assert.Contains(nameof(Ticket.Total), changed);

        // editing a line's quantity (the grid's Uds column) updates the totals; below 1 is not a quantity
        changed.Clear();
        line.Quantity = 0;
        Assert.Equal(1, line.Quantity);
        Assert.Equal(6.40m, ticket.Total);
        Assert.Contains(nameof(Ticket.Units), changed);

        // 10 % VAT included: 6.40 - 6.40 / 1.1
        Assert.Equal(0.58m, ticket.Vat);
    }

    [Fact]
    public void Catalog_StartsWithDemoProducts_AndRoundTripsThroughJson()
    {
        var path = Path.GetTempFileName();
        File.Delete(path);
        try
        {
            var catalog = Catalog.Open(path);
            Assert.Equal(20, catalog.Products.Count);
            Assert.Equal(21, catalog.NextId);

            catalog.Products[0].Name = "Agua mineral";
            catalog.Products[0].Price = 1.25m;
            catalog.Save();

            var again = Catalog.Open(path);
            Assert.Equal(("Agua mineral", 1.25m, "Bebidas"), (again.Products[0].Name, again.Products[0].Price, again.Products[0].Family));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ProductEditor_FiltersTheGrid_AndBindsItsSelectionBothWays()
    {
        var catalog = Catalog.Open(Path.Combine(Path.GetTempPath(), "helio-pos-missing.json"));
        var editor = new ProductEditorWindow(catalog);

        // the five Cafés: no other column holds "caf"
        editor.Filter = "caf";
        Assert.Equal(5, editor.Grid.RowCount);

        var latte = catalog.Products.Single(x => x.Name == "Café con leche");
        editor.Selected = latte;
        Assert.Same(latte, editor.Grid.SelectedItem);

        editor.Grid.SelectCell(0, 0);
        Assert.Equal("Café solo", editor.Selected?.Name);
        Assert.True(editor.HasSelection);

        // filtered out: the grid drops it and the binding clears the selection
        editor.Filter = "tapas";
        Assert.Equal(6, editor.Grid.RowCount);
        Assert.Null(editor.Selected);
        Assert.False(editor.IsDirty);
    }

    [Theory]
    [InlineData("SalesWindow.helio.xml")]
    [InlineData("PaymentWindow.helio.xml")]
    [InlineData("ProductEditorWindow.helio.xml")]
    public void Layouts_OpenInTheDesigner(string file)
    {
        var xml = File.ReadAllText(Path.Combine(PosDirectory(), file));
        var document = LayoutLoader.Load(xml, ControlRegistry.CreateDefault());
        Assert.StartsWith("HelioPos.", document.ClassName);
        Assert.Equal(LayoutWriter.Write(document), LayoutWriter.Write(LayoutLoader.Load(LayoutWriter.Write(document), ControlRegistry.CreateDefault())));
    }

    private static string PosDirectory([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "Samples", "HelioPos");
}
