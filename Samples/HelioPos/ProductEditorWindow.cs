using System.ComponentModel;
using Helio.Controls;

namespace HelioPos;

public partial class ProductEditorWindow : INotifyPropertyChanged
{
    private string _filter = "";
    private Product? _selected;
    private bool _dirty;
    private bool _closeConfirmed;

    public ProductEditorWindow(Catalog catalog)
    {
        Catalog = catalog;
        foreach (var product in catalog.Products)
            Watch(product);
        InitializeComponent();

        Closing += (_, e) =>
        {
            if (!_dirty || _closeConfirmed)
                return;

            e.Cancel = true;
            MessageBox.Show(this, "Hay cambios sin guardar.\n¿Guardarlos antes de cerrar?", "Productos", MessageBoxButtons.YesNoCancel, result =>
            {
                if (result == MessageBoxResult.Cancel)
                    return;
                if (result == MessageBoxResult.Yes)
                    Catalog.Save();
                _closeConfirmed = true;
                Close();
            });
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public Catalog Catalog { get; }

    public DataGrid Grid => grid;

    /// <summary>
    /// Text the grid filters its rows by, in any column
    /// </summary>
    public string Filter
    {
        get => _filter;
        set
        {
            _filter = value;
            Raise(nameof(Filter));
        }
    }

    /// <summary>
    /// The grid's current product, two-way: the detail card edits it
    /// </summary>
    public Product? Selected
    {
        get => _selected;
        set
        {
            if (_selected == value)
                return;

            _selected = value;
            Raise(nameof(Selected));
            Raise(nameof(HasSelection));
            Raise(nameof(NameError));
        }
    }

    public bool HasSelection => _selected is not null;

    public string NameError => _selected is { Name.Length: 0 } ? "El nombre es obligatorio" : "";

    public bool IsDirty => _dirty;

    private void Watch(Product product) => product.PropertyChanged += (_, e) =>
    {
        _dirty = true;
        UpdateTitle();
        if (product == _selected && e.PropertyName == nameof(Product.Name))
            Raise(nameof(NameError));
    };

    private void UpdateTitle() => Title = _dirty ? "Productos *" : "Productos";

    private void OnNew(object? sender, EventArgs e)
    {
        var product = new Product { Id = Catalog.NextId, Name = "Nuevo producto" };
        Watch(product);
        Catalog.Products.Add(product);
        Filter = "";
        Selected = product;
        _dirty = true;
        UpdateTitle();

        Focus(name);
        name.SelectAll();
    }

    private void OnDelete(object? sender, EventArgs e)
    {
        if (_selected is not { } product)
            return;

        MessageBox.Show(this, $"¿Eliminar «{product.Name}»?", "Productos", MessageBoxButtons.YesNo, result =>
        {
            if (result != MessageBoxResult.Yes)
                return;

            // the grid drops its selection when the item goes, and the binding clears Selected
            Catalog.Products.Remove(product);
            _dirty = true;
            UpdateTitle();
            status.Text = $"Eliminado: {product.Name}";
        });
    }

    private void OnSave(object? sender, EventArgs e)
    {
        if (Catalog.Products.Any(x => x.Name.Length == 0))
        {
            status.Text = "Hay productos sin nombre";
            return;
        }

        Catalog.Save();
        _dirty = false;
        UpdateTitle();
        status.Text = $"Guardado en {Catalog.Path}";
    }

    private void OnCloseClick(object? sender, EventArgs e) => Close();
}
