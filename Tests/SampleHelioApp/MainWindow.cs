using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Helio.Controls;
using Helio.Controls.Styling;

namespace SampleHelioApp;

public partial class MainWindow
{
    // style classes defined in Styles.css
    private static readonly (string Name, string StyleClass)[] PanelColors =
    [
        ("Azul", "card"),
        ("Verde", "card green"),
        ("Gris", "card gray")
    ];

    private static readonly (string Name, ThemeMode Mode)[] Themes =
    [
        ("Claro", ThemeMode.Light),
        ("Oscuro", ThemeMode.Dark),
        ("Sistema", ThemeMode.System)
    ];

    private readonly List<MenuItem> _contextMenu = [];
    private readonly List<MenuItem> _themeItems = [];
    private int _clicks;

    public MainWindow()
    {
        // before InitializeComponent, so {Loc} texts start translated
        Localization.Load("", "Strings.txt");
        Localization.Load("en", "Strings.en.txt");
        InitializeComponent();
        LoadStyles();
        BuildMenu();
        BuildLists();
        BuildScrollContent();
        SetTheme(ThemeMode);
    }

    // Styles.css is declared in the layout (StylesheetFiles), so the designer and its preview show it too
    private void LoadStyles()
    {
        // the app still works with the default theme
        if (StylesheetErrors.Count > 0)
            status.Text = StylesheetErrors[0];
    }

    private MenuItem Item(string text, Action action, string? shortcut = null)
    {
        var item = new MenuItem(text) { Shortcut = shortcut is null ? null : KeyGesture.Parse(shortcut) };
        item.Click += (_, _) => action();
        return item;
    }

    private MenuItem Item(string text, string message) => Item(text, () => status.Text = message);

    private void BuildMenu()
    {
        var recent = new MenuItem("&Recientes");
        recent.Items.Add(Item("ventana.helio.xml", "Abrir reciente: ventana.helio.xml"));
        recent.Items.Add(Item("dialogo.helio.xml", "Abrir reciente: dialogo.helio.xml"));

        var file = new MenuItem("&Archivo");
        file.Items.AddRange([
            Item("&Nuevo", () => MessageBox.Show(this, "¿Guardar los cambios antes de crear uno nuevo?", "Nuevo",
                MessageBoxButtons.YesNoCancel, result => status.Text = $"Nuevo: respuesta {result}"), "Ctrl+N"),
            Item("A&brir", () => status.Text = "Archivo > Abrir", "Ctrl+O"),
            new MenuItem("-"),
            recent,
            new MenuItem("-"),
            new MenuItem("Deshabilitado") { Enabled = false }
        ]);

        var theme = new MenuItem("&Tema");
        foreach (var (themeName, mode) in Themes)
        {
            var item = Item(themeName, () => SetTheme(mode));
            _themeItems.Add(item);
            theme.Items.Add(item);
        }

        // touch and kiosk: big targets with the on-screen keyboard, fullscreen, UI scale, a second window for the customer
        var view = new MenuItem("&Ver");
        view.Items.AddRange([
            Item("Modo &táctil", () => status.Text = (TouchMode = !TouchMode) ? "Modo táctil: toca un campo de texto" : "Modo táctil desactivado"),
            Item("&Pantalla completa", () => FullScreen = !FullScreen, "F11"),
            Item("Sin &bordes", () => Borderless = !Borderless),
            Item("&Escala 150 %", () => Scale = Scale == 1.5f ? SystemScale : 1.5f),
            new MenuItem("-"),
            Item("Pantalla de &cliente", OpenCustomerDisplay),
            new MenuItem("-"),
            Item("&Idioma: español / English", () =>
                Localization.Culture = CultureInfo.GetCultureInfo(Localization.Culture.TwoLetterISOLanguageName == "en" ? "es-ES" : "en-US"))
        ]);

        var help = new MenuItem("A&yuda");
        help.Items.Add(Item("Ventana &modal...", OpenModal));
        help.Items.Add(Item("&Acerca de", () => MessageBox.Show(this,
            $"Helio 0.1.0\nUI ligera para C# sobre SDL2, compatible con NativeAOT.\nTema actual: {(IsDarkMode ? "oscuro" : "claro")}",
            "Acerca de"), "F1"));

        menu.Items.AddRange([file, theme, view, help]);

        var resetCounter = Item("Resetear contador", () =>
            MessageBox.Show(this, $"¿Poner el contador a cero?\nAhora vale {_clicks}.", "Resetear", MessageBoxButtons.YesNo, result =>
            {
                if (result == MessageBoxResult.Yes)
                    counter.Text = $"Clicks: {_clicks = 0}";
            }));
        _contextMenu.AddRange([resetCounter, Item("Limpiar estado", "")]);
    }

    // a second native window that blocks this one until it closes
    private void OpenModal()
    {
        var dialog = new Window { Title = "Ventana modal", Size = new(380, 140), ThemeMode = ThemeMode };
        var close = new Button { Text = "Cerrar", Position = new(270, 90), Size = new(90, 30), IsDefault = true };
        close.Click += (_, _) => dialog.Close();
        dialog.Add(new Label { Text = "La ventana principal espera a que cierres esta.", Position = new(20, 30) });
        dialog.Add(close);
        dialog.Closed += (_, _) => status.Text = "Ventana modal cerrada";
        ShowModal(dialog);
    }

    private Window? _customer;

    // on the second monitor and fullscreen when there is one, a normal window otherwise
    private void OpenCustomerDisplay()
    {
        _customer?.Close();
        bool second = Host?.DisplayCount > 1;
        _customer = new Window { Title = "Cliente", Size = new(480, 270), Display = 1, FullScreen = second, ThemeMode = ThemeMode.Dark };
        _customer.Add(new Label { Text = "¡Bienvenido!", FontSize = 48, Position = new(40, 60) });
        _customer.Add(new Label { Text = $"Productos en la tabla: {Products.Count}", FontSize = 24, Position = new(40, 150) });
        ShowWindow(_customer);
        status.Text = second ? "Pantalla de cliente en el monitor 2" : "Solo hay un monitor: pantalla de cliente en ventana";
    }

    // closes the customer display with the main window
    protected override void OnDestroy()
    {
        _customer?.Close();
        base.OnDestroy();
    }

    private void SetTheme(ThemeMode mode)
    {
        ThemeMode = mode;

        // the selected theme is marked in the menu; the title updates while the window is open
        int index = Array.FindIndex(Themes, x => x.Mode == mode);
        for (int i = 0; i < _themeItems.Count; i++)
            _themeItems[i].Text = (i == index ? "• " : "   ") + Themes[i].Name;

        Title = $"Helio Sample - tema {Themes[index].Name.ToLowerInvariant()}";
    }

    private void BuildLists()
    {
        foreach (var (colorName, _) in PanelColors)
            panelColor.Items.Add(colorName);
        panelColor.SelectedIndex = 0;

        fruits.Items.AddRange(["Manzana", "Pera", "Naranja", "Plátano", "Uva", "Kiwi", "Mango", "Fresa", "Cereza", "Melón"]);

        var core = new TreeNode("Helio.Core") { Nodes = { new TreeNode("HelioRuntime"), new TreeNode("HelioApp") } };
        var controls = new TreeNode("Helio.Controls") { IsExpanded = false };
        foreach (var control in new[] { "Button", "CheckBox", "ComboBox", "FlowPanel", "GridPanel", "GroupBox", "ImageView", "Label", "ListBox", "MenuBar", "MessageBox",
                     "NumericUpDown", "Panel", "ProgressBar", "RadioButton", "ScrollPanel", "Slider", "SplitContainer", "Splitter", "TabControl", "TextBox", "TreeView" })
            controls.Nodes.Add(new TreeNode(control));
        var styling = new TreeNode("Helio.Controls.Styling") { IsExpanded = false, Nodes = { new TreeNode("Stylesheet") } };
        var rendering = new TreeNode("Helio.Rendering") { Nodes = { new TreeNode("SdlWindow"), new TreeNode("SdlRenderContext") } };

        tree.Nodes.Add(new TreeNode("Helio") { Nodes = { core, controls, styling, rendering } });
    }

    private void BuildScrollContent()
    {
        for (int i = 0; i < 15; i++)
        {
            var button = new Button { Text = $"Botón {i + 1}", Position = new(10 + i % 5 * 120, 10 + i / 5 * 60), Size = new(110, 40) };
            button.Click += (_, _) => status.Text = $"{button.Text} pulsado";
            scroll.Add(button);
        }

        // far right so the horizontal bar shows up
        scroll.Add(new Label { Text = "Fin del contenido →", Position = new(640, 75) });
    }

    protected override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button == MouseButton.Right)
            ShowContextMenu(_contextMenu, position);
    }

    private void OnGreet(object? sender, EventArgs e)
    {
        if (name.Text.Length == 0)
        {
            MessageBox.Show(this, "Escribe un nombre en el cuadro de texto primero.", "Saludar");
            return;
        }

        output.Text = $"Hola, {name.Text}!";
    }

    private void OnIncrement(object? sender, EventArgs e) => counter.Text = $"Clicks: {++_clicks}";

    private void OnShowPanelChanged(object? sender, EventArgs e) => panel.IsVisible = showPanel.Checked;

    // disabling the button shows Button.primary:disabled from Styles.css
    private void OnEnableIncrementChanged(object? sender, EventArgs e) => increment.Enabled = enableIncrement.Checked;

    private void OnPanelColorChanged(object? sender, EventArgs e) =>
        panel.StyleClass = PanelColors[Math.Max(panelColor.SelectedIndex, 0)].StyleClass;

    private void OnFruitChanged(object? sender, EventArgs e) => status.Text = $"Fruta: {fruits.SelectedItem}";

    private void OnTreeChanged(object? sender, EventArgs e) => status.Text = $"Nodo: {tree.SelectedNode?.Text}";

    private void OnSplitterMoved(object? sender, EventArgs e) => status.Text = $"Panel lateral: {sidebar.Size.X:0} px";

    private void OnSplitMoved(object? sender, EventArgs e) =>
        status.Text = $"SplitterDistance: {((SplitContainer)sender!).SplitterDistance:0} px";

    private static readonly string[] Families = ["Bebidas", "Cafés", "Bollería", "Tapas"];

    /// <summary>
    /// Bound by the Tabla tab: the grid's rows and the count label follow it
    /// </summary>
    public ObservableCollection<Product> Products { get; } = new(Enumerable.Range(1, 1000)
        .Select(i => new Product($"Producto {i}", i * 7 % 50, 0.5m + i % 40 * 0.25m, i % 3 != 0, Families[i % Families.Length])));

    private void OnAddProduct(object? sender, EventArgs e)
    {
        Products.Add(new Product($"Producto {Products.Count + 1}", 0, 1, true, Families[0]));
        grid.SelectCell(grid.RowCount - 1, 0);
        Focus(grid);
    }

    private void OnCellChanged(object? sender, DataGridCellEventArgs e) =>
        status.Text = $"{((Product)e.Item).Name}: {e.Column.Header} = {e.Column.FormatValue(e.Column.Value!(e.Item))}";

    private void OnToast(object? sender, EventArgs e) => ShowToast("Guardado");

    private void OnCopyAddress(object? sender, EventArgs e) => billing.CopyFrom(shipping);

    private void OnTabChanged(object? sender, EventArgs e) => status.Text = $"Pestaña: {tabs.SelectedPage?.Text}";

    // fires for the radio that was unchecked too, so only report the new one
    private void OnOptionChanged(object? sender, EventArgs e)
    {
        if (sender is RadioButton { Checked: true } radio)
            status.Text = $"{radio.GroupName}: {radio.Text}";
    }

    private void OnVolumeChanged(object? sender, EventArgs e)
    {
        volumeLabel.Text = $"{volume.Value:0} %";
        progress.Value = volume.Value;
    }

    // the NIF letter is the number modulo 23 in this table
    private void OnNifChanged(object? sender, EventArgs e) =>
        nif.ErrorText = nif.IsMaskCompleted && "TRWAGMYFPDXBNJZSQVHLCKE"[int.Parse(nif.RawText[..8]) % 23] != char.ToUpperInvariant(nif.RawText[8])
            ? "La letra del NIF no corresponde al número"
            : "";

    private void OnQuantityChanged(object? sender, EventArgs e) =>
        quantityLabel.Text = $"Total: {(quantity.Value * 2).ToString("0.00", CultureInfo.InvariantCulture)} €";

    private void OnStretchChanged(object? sender, EventArgs e)
    {
        if (sender is not RadioButton { Checked: true } radio)
            return;

        logo.Stretch = radio == stretchFill ? ImageStretch.Fill : radio == stretchNone ? ImageStretch.None : ImageStretch.Uniform;
        status.Text = $"Ajuste de imagen: {logo.Stretch}";
    }
}

public sealed class Product(string name, int stock, decimal price, bool active, string family)
{
    public string Name { get; set; } = name;
    public int Stock { get; set; } = stock;
    public decimal Price { get; set; } = price;
    public bool Active { get; set; } = active;
    public string Family { get; set; } = family;
}
