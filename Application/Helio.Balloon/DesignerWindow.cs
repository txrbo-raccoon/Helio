using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Controls.Styling;

namespace Helio.Balloon;

public partial class DesignerWindow
{
    private const string Css = """
        DesignCanvas { background-color: var(--control); }
        PropertyGrid { background-color: var(--menu); }
        FileDialog { background-color: var(--surface); border-color: var(--popup-border); }
        ZonePicker { background-color: var(--surface); border-color: var(--popup-border); zone-color: var(--control); check-color: var(--accent); color: var(--text); }
        DropDownButton { background-color: var(--control); border-color: var(--input-border); color: var(--text); }
        DropDownButton:hover { background-color: var(--control-hover); }
        TextBox.invalid, Label.error { color: #C80000; }
        Label.set { color: var(--accent); }

        @media (prefers-color-scheme: dark) {
            DesignCanvas { background-color: #181818; }
            TextBox.invalid, Label.error { color: #FF6B6B; }
        }
        """;

    private readonly ControlRegistry _registry = ControlRegistry.CreateDefault();
    private readonly List<ControlType> _paletteTypes = [];
    // null until the document is saved or opened from a file
    private string? _path;
    private bool _dirty;
    // set once the user agreed to lose unsaved changes, so the second Close goes through
    private bool _closeConfirmed;
    private bool _rebuildingTree;

    /// <param name="path">Layout to edit, created on save when it doesn't exist; null for a new untitled layout</param>
    public DesignerWindow(string? path)
    {
        InitializeComponent();
        Closing += (_, e) =>
        {
            if (!_dirty || _closeConfirmed)
                return;

            e.Cancel = true;
            ConfirmDiscard(() =>
            {
                _closeConfirmed = true;
                Close();
            });
        };
        Stylesheets.Add(Stylesheet.Parse(Css));

        canvas.Registry = _registry;
        canvas.Failed += (_, message) => status.Text = message;

        BuildMenu();

        if (path is null || !Open(path))
            SetDocument(Blank("MainWindow"), null);
    }

    public DesignCanvas Canvas => canvas;
    public string? FilePath => _path;
    public bool IsDirty => _dirty;

    private void BuildMenu()
    {
        var file = new MenuItem("&File");
        file.Items.AddRange([
            Command("&New", New, "Ctrl+N"),
            Command("&Open...", OpenWithDialog, "Ctrl+O"),
            new MenuItem("-"),
            Command("&Save", Save, "Ctrl+S"),
            Command("Save &As...", SaveAs, "Ctrl+Shift+S")
        ]);

        // no Delete shortcut: it would take the key from the property grid's text boxes
        var edit = new MenuItem("&Edit");
        edit.Items.AddRange([
            Command("Bring to &Front", () => OnSelected(canvas.BringToFront)),
            Command("Send to &Back", () => OnSelected(canvas.SendToBack)),
            new MenuItem("-"),
            Command("&Delete", () => OnSelected(canvas.Delete))
        ]);

        var view = new MenuItem("&View");
        view.Items.AddRange([
            Command("&Preview", Preview, "F5"),
            new MenuItem("-"),
            Command("&Light theme", () => ThemeMode = ThemeMode.Light),
            Command("&Dark theme", () => ThemeMode = ThemeMode.Dark),
            Command("&System theme", () => ThemeMode = ThemeMode.System)
        ]);

        menu.Items.AddRange([file, edit, view]);
    }

    private Window? _preview;

    /// <summary>
    /// Opens the layout as a real, interactive window, built from what would be saved. Handlers aren't wired:
    /// they live in the app's code. A new preview replaces the previous one.
    /// </summary>
    public void Preview()
    {
        if (canvas.Document is null)
            return;

        LayoutDocument copy;
        try
        {
            copy = LayoutLoader.Load(LayoutWriter.Write(canvas.Document), _registry);
        }
        catch (LayoutException ex)
        {
            status.Text = $"Preview failed: {ex.Message}";
            return;
        }

        // a reloaded Window also reloads its StylesheetFiles, so the preview looks like the app
        var window = copy.Root.Control as Window ?? WrapInWindow(copy.Root.Control);
        window.Title = $"Preview - {window.Title}";

        _preview?.Close();
        _preview = window;
        ShowWindow(window);
        status.Text = "Preview opened. Event handlers don't run in the preview.";
    }

    // a layout whose root isn't a Window still previews, in a window its size
    private static Window WrapInWindow(Control root)
    {
        var window = new Window { Title = root.GetType().Name, Size = root.Position + root.Size };
        window.Add(root);
        return window;
    }

    // the preview belongs to the designer, so it closes with it
    protected override void OnDestroy()
    {
        base.OnDestroy();
        _preview?.Close();
    }

    private void OnSelected(Action<LayoutNode> action)
    {
        if (canvas.Selected is { } node)
            action(node);
    }

    private static MenuItem Command(string text, Action action, string? shortcut = null)
    {
        var item = new MenuItem(text) { Shortcut = shortcut is null ? null : KeyGesture.Parse(shortcut) };
        item.Click += (_, _) => action();
        return item;
    }

    public void New() => ConfirmDiscard(() => SetDocument(Blank("MainWindow"), null));

    public void OpenWithDialog() => ConfirmDiscard(() => FileDialog.Show(this, save: false, StartFolder(), path => Open(path)));

    public void Save()
    {
        if (_path is null)
            SaveAs();
        else
            Write(_path);
    }

    public void SaveAs()
    {
        if (canvas.Document is not null)
            FileDialog.Show(this, save: true, StartFolder(), Write);
    }

    /// <summary>
    /// Loads the file, or starts a new layout named after it when it doesn't exist. On error the current document stays.
    /// </summary>
    public bool Open(string path)
    {
        try
        {
            bool exists = File.Exists(path);
            var name = Path.GetFileName(path);
            if (name.EndsWith(FileDialog.Extension, StringComparison.OrdinalIgnoreCase))
                name = name[..^FileDialog.Extension.Length];

            // relative image and stylesheet paths in the layout start from its folder, as they would next to the app; set before loading
            Assets.BaseDirectory = Path.GetDirectoryName(Path.GetFullPath(path))!;
            if (Directory.Exists(Assets.BaseDirectory))
                _registry.RegisterFrames(Assets.BaseDirectory);
            SetDocument(exists ? LayoutLoader.Load(File.ReadAllText(path), _registry) : Blank(name), path);
            status.Text = exists ? path : $"{path} (new, created on save)";

            if (canvas.Document?.Root.Control is Window { StylesheetErrors.Count: > 0 } root)
                status.Text = $"Stylesheet not applied: {root.StylesheetErrors[0]}";
            return true;
        }
        catch (Exception ex) when (ex is LayoutException or IOException or UnauthorizedAccessException)
        {
            status.Text = $"Could not open {path}: {ex.Message}";
            return false;
        }
    }

    private void Write(string path)
    {
        try
        {
            File.WriteAllText(path, LayoutWriter.Write(canvas.Document!));
            _path = path;
            Assets.BaseDirectory = Path.GetDirectoryName(path)!;
            _dirty = false;
            UpdateTitle();
            status.Text = $"Saved {path}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            status.Text = $"Could not save: {ex.Message}";
        }
    }

    private void SetDocument(LayoutDocument document, string? path)
    {
        canvas.Document = document;
        _path = path;
        _dirty = false;
        UpdateTitle();
        RefreshPalette();
    }

    // frames come from the layout's folder; a layout can't contain itself
    private void RefreshPalette()
    {
        var className = canvas.Document?.ClassName;
        canvas.Tool = null;
        palette.SelectedIndex = -1;
        _paletteTypes.Clear();
        // a split container creates its own panels
        _paletteTypes.AddRange(_registry.Types.Where(t => t.Create is not null && t.ClrType != typeof(Window) && t.ClrType != typeof(SplitterPanel) && t.FullName != className)
            .OrderBy(t => t.IsFrame).ThenBy(t => t.Name));
        palette.Items.Clear();
        palette.Items.AddRange(_paletteTypes.Select(t => t.IsFrame ? $"{t.Name} (frame)" : t.Name));
    }

    private void ConfirmDiscard(Action proceed)
    {
        if (!_dirty)
        {
            proceed();
            return;
        }

        MessageBox.Show(this, "The layout has unsaved changes.\nDiscard them?", "Balloon", MessageBoxButtons.YesNo, result =>
        {
            if (result == MessageBoxResult.Yes)
                proceed();
        });
    }

    private string StartFolder() => Path.GetDirectoryName(_path) ?? Environment.CurrentDirectory;

    private void UpdateTitle() =>
        Title = $"Balloon - {(_path is null ? "untitled" : Path.GetFileName(_path))}{(_dirty ? " *" : "")}";

    private LayoutDocument Blank(string className)
    {
        if (!LayoutLoader.IsIdentifier(className))
            className = "MainWindow";

        return LayoutLoader.Load($"<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='{className}' Size='640,480' />", _registry);
    }

    private void OnPaletteChanged(object? sender, EventArgs e) =>
        canvas.Tool = palette.SelectedIndex >= 0 ? _paletteTypes[palette.SelectedIndex] : null;

    private void OnCanvasSelectionChanged(object? sender, EventArgs e)
    {
        properties.Show(canvas, canvas.Selected);
        RebuildTree();
    }

    private void OnCanvasChanged(object? sender, EventArgs e)
    {
        _dirty = true;
        UpdateTitle();

        // the tool was used
        if (canvas.Tool is null && palette.SelectedIndex >= 0)
            palette.SelectedIndex = -1;

        RebuildTree();
    }

    private void OnHierarchyChanged(object? sender, EventArgs e)
    {
        if (!_rebuildingTree)
            canvas.Selected = hierarchy.SelectedNode?.Tag as LayoutNode;
    }

    private void RebuildTree()
    {
        var collapsed = Flatten(hierarchy.Nodes).Where(x => !x.IsExpanded).Select(x => x.Tag).ToHashSet();

        _rebuildingTree = true;
        hierarchy.Nodes.Clear();
        hierarchy.SelectedNode = null;

        if (canvas.Document is { } document)
            hierarchy.Nodes.Add(TreeNodeFor(document.Root, collapsed));

        hierarchy.SelectedNode = Flatten(hierarchy.Nodes).FirstOrDefault(x => x.Tag == canvas.Selected);
        _rebuildingTree = false;
    }

    private static TreeNode TreeNodeFor(LayoutNode node, HashSet<object?> collapsed)
    {
        var treeNode = new TreeNode(node.Name is null ? node.Type.Name : $"{node.Name} ({node.Type.Name})")
        {
            Tag = node,
            IsExpanded = !collapsed.Contains(node)
        };

        treeNode.Nodes.AddRange(node.Children.Select(child => TreeNodeFor(child, collapsed)));
        return treeNode;
    }

    private static IEnumerable<TreeNode> Flatten(IEnumerable<TreeNode> nodes) => nodes.SelectMany(x => Flatten(x.Nodes).Prepend(x));
}
