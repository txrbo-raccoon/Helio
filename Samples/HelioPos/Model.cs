using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HelioPos;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        Raise(name);
        return true;
    }

    protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class Product : Observable
{
    private string _name = "";
    private string _family = Catalog.Families[0];
    private decimal _price;
    private decimal _vatRate = 10;
    private int _stock;
    private bool _active = true;

    public int Id { get; set; }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Family { get => _family; set => Set(ref _family, value); }
    public decimal Price { get => _price; set => Set(ref _price, value); }

    /// <summary>
    /// VAT percentage included in <see cref="Price"/>
    /// </summary>
    public decimal VatRate { get => _vatRate; set => Set(ref _vatRate, value); }
    public int Stock { get => _stock; set => Set(ref _stock, value); }
    public bool Active { get => _active; set => Set(ref _active, value); }
}

public sealed class TicketLine(Product product) : Observable
{
    private int _quantity = 1;

    public Product Product => product;
    public string Name => product.Name;
    public decimal Price => product.Price;

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (Set(ref _quantity, Math.Max(value, 1)))
                Raise(nameof(Total));
        }
    }

    public decimal Total => Price * Quantity;

    /// <summary>
    /// VAT inside the total, prices being VAT-inclusive
    /// </summary>
    public decimal Vat => Total - Total / (1 + product.VatRate / 100);
}

/// <summary>
/// A family button on the sales screen
/// </summary>
public sealed class FamilyChoice(string name) : Observable
{
    private bool _selected;

    public string Name => name;
    public bool Selected { get => _selected; set => Set(ref _selected, value); }
}

public sealed class Ticket : Observable
{
    public Ticket() => Lines.CollectionChanged += OnLinesChanged;

    public ObservableCollection<TicketLine> Lines { get; } = [];

    public decimal Total => Lines.Sum(x => x.Total);
    public decimal Vat => Math.Round(Lines.Sum(x => x.Vat), 2);
    public int Units => Lines.Sum(x => x.Quantity);

    /// <summary>
    /// One more of the product: a new line, or one more unit on its line
    /// </summary>
    public TicketLine Add(Product product)
    {
        var line = Lines.FirstOrDefault(x => x.Product == product);
        if (line is null)
            Lines.Add(line = new TicketLine(product));
        else
            line.Quantity++;

        return line;
    }

    public void Clear() => Lines.Clear();

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (TicketLine line in e.NewItems ?? Array.Empty<TicketLine>())
            line.PropertyChanged += OnLineChanged;
        foreach (TicketLine line in e.OldItems ?? Array.Empty<TicketLine>())
            line.PropertyChanged -= OnLineChanged;

        RaiseTotals();
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e) => RaiseTotals();

    private void RaiseTotals()
    {
        Raise(nameof(Total));
        Raise(nameof(Vat));
        Raise(nameof(Units));
    }
}

/// <summary>
/// Products, kept in a JSON file next to the app
/// </summary>
public sealed class Catalog(string path)
{
    public static readonly string[] Families = ["Bebidas", "Cafés", "Bollería", "Tapas"];

    public string Path => path;
    public ObservableCollection<Product> Products { get; } = [];

    public int NextId => Products.Count == 0 ? 1 : Products.Max(x => x.Id) + 1;

    /// <summary>
    /// Loads the file, or a demo catalog when it doesn't exist yet
    /// </summary>
    public static Catalog Open(string path)
    {
        var catalog = new Catalog(path);
        var products = File.Exists(path)
            ? JsonSerializer.Deserialize(File.ReadAllText(path), PosJson.Default.ListProduct) ?? []
            : Demo();

        foreach (var product in products)
            catalog.Products.Add(product);

        return catalog;
    }

    public void Save() => File.WriteAllText(path, JsonSerializer.Serialize(Products.ToList(), PosJson.Default.ListProduct));

    private static List<Product> Demo()
    {
        (string Name, string Family, decimal Price)[] items =
        [
            ("Agua", "Bebidas", 1.20m), ("Refresco", "Bebidas", 2.00m), ("Zumo", "Bebidas", 2.50m), ("Caña", "Bebidas", 2.20m),
            ("Vino", "Bebidas", 2.80m), ("Café solo", "Cafés", 1.30m), ("Cortado", "Cafés", 1.40m), ("Café con leche", "Cafés", 1.60m),
            ("Capuchino", "Cafés", 2.20m), ("Infusión", "Cafés", 1.50m), ("Croissant", "Bollería", 1.80m), ("Napolitana", "Bollería", 2.00m),
            ("Magdalena", "Bollería", 1.20m), ("Tostada", "Bollería", 2.20m), ("Bravas", "Tapas", 4.50m), ("Tortilla", "Tapas", 3.50m),
            ("Croquetas", "Tapas", 5.00m), ("Calamares", "Tapas", 7.50m), ("Ensaladilla", "Tapas", 4.00m), ("Jamón", "Tapas", 12.00m)
        ];

        return items.Select((x, i) => new Product
        {
            Id = i + 1, Name = x.Name, Family = x.Family, Price = x.Price, VatRate = 10, Stock = 20 + i * 3 % 17
        }).ToList();
    }
}

[JsonSerializable(typeof(List<Product>))]
[JsonSourceGenerationOptions(WriteIndented = true)]
internal sealed partial class PosJson : JsonSerializerContext;
