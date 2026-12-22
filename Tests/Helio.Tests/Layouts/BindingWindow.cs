using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Helio.Controls;

namespace Helio.Tests.Layouts;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

public sealed class Customer : Observable
{
    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }
}

public sealed class Product : Observable
{
    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }
    public decimal Price { get; set; }
    public string Family { get; set; } = "";
    public Customer? Customer { get; set; }
}

public sealed class OrderModel : Observable
{
    private Customer? _customer = new() { Name = "Ana" };
    public Customer? Customer { get => _customer; set => Set(ref _customer, value); }

    private int _quantity = 3;
    public int Quantity { get => _quantity; set => Set(ref _quantity, value); }

    private bool _active = true;
    public bool Active { get => _active; set => Set(ref _active, value); }

    private DateTime? _date;
    public DateTime? Date { get => _date; set => Set(ref _date, value); }

    private int _colorIndex = 1;
    public int ColorIndex { get => _colorIndex; set => Set(ref _colorIndex, value); }

    public ObservableCollection<string> Fruits { get; } = ["Manzana", "Pera"];
    public ObservableCollection<int> Sales { get; } = [120, 80, 150];
    public ObservableCollection<Product> Products { get; } = [new() { Name = "Café", Price = 1.5m, Family = "Bebidas" }];
}

public partial class BindingWindow : INotifyPropertyChanged
{
    public int Saves;

    public BindingWindow() => InitializeComponent();

    private OrderModel _model = new();

    public OrderModel Model
    {
        get => _model;
        set
        {
            _model = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Model)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public MenuBar Menu => menu;
    public MenuItem Save => save;
    public TextBox NameBox => name;
    public Label QuantityText => quantityText;
    public NumericUpDown Quantity => quantity;
    public CheckBox Active => active;
    public DatePicker Date => date;
    public ListBox Fruits => fruits;
    public ComboBox Color => color;
    public TreeView Tree => tree;
    public DataGrid Grid => grid;
    public Chart Sales => sales;
    public Chart FixedChart => fixedChart;
    public Label Greeting => greeting;

    private void OnSave(object? sender, EventArgs e) => Saves++;
}
