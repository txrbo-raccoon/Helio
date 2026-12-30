namespace HelioMobile;

public partial class MainWindow : Helio.Controls.Window
{
    public MainWindow()
    {
        Helio.Controls.Localization.Load("", "Strings.txt");
        InitializeComponent();
        // enough rows to pan
        for (int i = 1; i <= 50; i++)
            list.Items.Add($"Fila {i}");
    }

    private void OnAdd(object? sender, EventArgs e)
    {
        if (input.Text.Length == 0)
            return;

        list.Items.Insert(0, input.Text);
        ShowToast($"{Helio.Controls.Localization.Get("Added")}: {input.Text}");
        input.Text = "";
    }

    private void OnKeyboardChanged(object? sender, EventArgs e) => TouchMode = helioKeyboard.Checked;
}
