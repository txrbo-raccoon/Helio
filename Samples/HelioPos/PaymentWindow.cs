using System.ComponentModel;

namespace HelioPos;

public partial class PaymentWindow : INotifyPropertyChanged
{
    private decimal _given;

    public PaymentWindow(decimal total)
    {
        Total = total;
        _given = total;
        InitializeComponent();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public decimal Total { get; }

    public decimal Given
    {
        get => _given;
        set
        {
            _given = value;
            given.ErrorText = "";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Given)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Change)));
        }
    }

    public decimal Change => Math.Max(Given - Total, 0);

    public bool Paid { get; private set; }

    // the keypad types into the amount box, so it starts focused with its text selected
    protected override void OnCreate()
    {
        base.OnCreate();
        Focus(given);
        given.SelectAll();
    }

    private void OnPay(object? sender, EventArgs e)
    {
        if (Given < Total)
        {
            given.ErrorText = $"Faltan {Total - Given:C2}";
            return;
        }

        Paid = true;
        Close();
    }

    private void OnCancel(object? sender, EventArgs e) => Close();
}
