using System.Collections.ObjectModel;
using Helio.Controls;

namespace HelioPos;

public partial class SalesWindow
{
    private const string All = "Todos";

    private readonly Catalog _catalog;
    private ProductEditorWindow? _editor;

    public Ticket Ticket { get; } = new();

    public ObservableCollection<FamilyChoice> Families { get; } = new(Catalog.Families.Prepend(All).Select(x => new FamilyChoice(x)));

    /// <summary>
    /// Active products of the chosen family, one button each
    /// </summary>
    public ObservableCollection<Product> Shown { get; } = [];

    public SalesWindow(Catalog catalog)
    {
        _catalog = catalog;
        Choose(Families[0]);
        InitializeComponent();
    }

    // converters for the templates
    private static string FamilyClass(bool selected) => selected ? "family selected" : "family";
    private static string ProductText(Product product) => $"{product.Name}\n{product.Price:C2}";

    private void Choose(FamilyChoice family)
    {
        foreach (var choice in Families)
            choice.Selected = choice == family;

        Shown.Clear();
        foreach (var product in _catalog.Products.Where(x => x.Active && (family.Name == All || x.Family == family.Name)))
            Shown.Add(product);
    }

    // template buttons carry their item
    private void OnFamily(object? sender, EventArgs e) => Choose((FamilyChoice)((Control)sender!).DataItem!);

    private void OnProduct(object? sender, EventArgs e) => Select(Ticket.Add((Product)((Control)sender!).DataItem!));

    private TicketLine? Current => ticket.SelectedItem as TicketLine;

    private void Select(TicketLine line)
    {
        ticket.SelectedItem = line;
        status.Text = $"{line.Name} × {line.Quantity}";
    }

    private void OnMore(object? sender, EventArgs e)
    {
        if (Current is { } line)
            line.Quantity++;
    }

    private void OnLess(object? sender, EventArgs e)
    {
        if (Current is not { } line)
            return;

        if (line.Quantity > 1)
            line.Quantity--;
        else
            Ticket.Lines.Remove(line);
    }

    private void OnRemove(object? sender, EventArgs e)
    {
        if (Current is { } line)
            Ticket.Lines.Remove(line);
    }

    private void OnPay(object? sender, EventArgs e)
    {
        if (Ticket.Lines.Count == 0)
        {
            status.Text = "El ticket está vacío";
            return;
        }

        var payment = new PaymentWindow(Ticket.Total);
        payment.Closed += (_, _) =>
        {
            if (!payment.Paid)
                return;

            status.Text = $"Cobrado {Ticket.Total:C2} · cambio {payment.Change:C2}";
            Ticket.Clear();
        };
        ShowModal(payment);
    }

    private void OnProducts(object? sender, EventArgs e)
    {
        if (_editor is not null)
            return;

        // owned: it closes with the POS, after its own unsaved-changes question
        _editor = new ProductEditorWindow(_catalog) { Owner = this };
        // the editor may have added, renamed, moved or deactivated products
        _editor.Closed += (_, _) =>
        {
            _editor = null;
            Choose(Families.First(x => x.Selected));
        };
        ShowWindow(_editor);
    }
}
