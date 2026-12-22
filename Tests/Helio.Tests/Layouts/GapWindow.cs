using System.Collections.ObjectModel;
using System.ComponentModel;
using Helio.Controls;

namespace Helio.Tests.Layouts;

public sealed class GapItem(string name, decimal price) : Observable
{
    private string _name = name;
    public string Name { get => _name; set => Set(ref _name, value); }
    public decimal Price => price;
    public override string ToString() => $"#{Name}";
}

public partial class GapWindow : INotifyPropertyChanged
{
    public GapWindow() => InitializeComponent();

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public ObservableCollection<GapItem> Items { get; } = [new("Uno", 1.5m), new("Dos", 2m), new("Tres", 10m)];

    private decimal _total = 12.5m;
    public decimal Total { get => _total; set { _total = value; Raise(nameof(Total)); } }

    private string? _letter = "b";
    public string? Letter { get => _letter; set { _letter = value; Raise(nameof(Letter)); } }

    private GapItem? _current;
    public GapItem? Current { get => _current; set { _current = value; Raise(nameof(Current)); } }

    private string _search = "";
    public string Search { get => _search; set { _search = value; Raise(nameof(Search)); } }

    public List<object?> Clicked { get; } = [];

    private static string Shout(string? text) => (text ?? "").ToUpperInvariant() + "!";
    private string Describe(GapWindow window) => $"{window.Items.Count} items, letter {window.Letter}";

    private void OnItem(object? sender, EventArgs e) => Clicked.Add(((Control)sender!).DataItem);

    public FlowPanel ItemsPanel => items;
    public Label TotalLabel => total;
    public Label ShoutLabel => shout;
    public Label CountLabel => count;
    public ComboBox Combo => combo;
    public DataGrid Grid => grid;
    public GridPanel Form => form;
    public Label Right => right;
}
