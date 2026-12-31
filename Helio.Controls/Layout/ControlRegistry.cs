namespace Helio.Controls.Layout;

/// <summary>
/// Hand-written table of the control types a runtime-loaded layout can use, so loading needs no reflection
/// </summary>
public sealed class ControlRegistry
{
    private readonly Dictionary<string, ControlType> _types = new(StringComparer.Ordinal);

    public IEnumerable<ControlType> Types => _types.Values;

    public ControlType? Find(string fullName) => _types.GetValueOrDefault(fullName);

    /// <summary>
    /// Adds a type. It inherits the members of its nearest registered base class.
    /// </summary>
    /// <param name="create">Null for abstract types</param>
    public ControlType<T> Register<T>(Func<T>? create) where T : Control
    {
        ControlType? baseType = null;
        for (var clr = typeof(T).BaseType; clr is not null && baseType is null; clr = clr.BaseType)
            baseType = Find(clr.FullName!);

        var type = new ControlType<T>(create, baseType);
        _types.Add(type.FullName, type);
        return type;
    }

    private readonly HashSet<string> _loadingFrames = new(StringComparer.Ordinal);

    /// <summary>
    /// Registers every <c>*.helio.xml</c> under <paramref name="folder"/> whose root isn't a <see cref="Window"/> as a control
    /// named after its x:Class (a frame, like Delphi's TFrame), replacing the frames registered before.
    /// Each use loads the file again, so it shows what is saved.
    /// </summary>
    // shortcut: only the folder of the open layout and its subfolders (4 levels, no bin/obj), and the frame's own C# properties are unknown; read the .csproj if projects spread layouts wider
    public void RegisterFrames(string folder)
    {
        foreach (var frame in _types.Values.Where(x => x.IsFrame).ToList())
            _types.Remove(frame.FullName);

        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true };
        var pending = new List<(string Path, string Class, string Root)>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.helio.xml", options))
        {
            var relative = Path.GetRelativePath(folder, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (relative.Any(x => x is "bin" or "obj") || LayoutLoader.ReadHeader(path) is not var (className, rootType))
                continue;
            if (rootType != typeof(Window).FullName && !_types.ContainsKey(className))
                pending.Add((path, className, rootType));
        }

        // a frame can be the root of another frame, so register in rounds until nothing more resolves
        for (bool progress = true; progress;)
        {
            progress = false;
            foreach (var (path, className, rootName) in pending.ToList())
            {
                if (Find(rootName) is not { Create: not null } rootType)
                    continue;

                _types[className] = new ControlType(rootType.ClrType, () => LoadFrame(path, className), rootType, className);
                pending.RemoveAll(x => x.Class == className);
                progress = true;
            }
        }
    }

    private Control LoadFrame(string path, string className)
    {
        if (!_loadingFrames.Add(className))
            throw new LayoutException("HELIO004", $"Frame '{className}' contains itself", 0, 0);

        try
        {
            return LayoutLoader.Load(File.ReadAllText(path), this).Root.Control;
        }
        finally
        {
            _loadingFrames.Remove(className);
        }
    }

    private static void ReplaceItems<T>(List<T> items, List<T> value)
    {
        var copy = value.ToList();
        items.Clear();
        items.AddRange(copy);
    }

    /// <summary>
    /// Registry with every public control of Helio.Controls. Custom controls are registered on top.
    /// </summary>
    public static ControlRegistry CreateDefault()
    {
        var registry = new ControlRegistry();

        registry.Register<Control>(null)
            .Property("Position", c => c.Position, (c, v) => c.Position = v)
            .Property("Size", c => c.Size, (c, v) => c.Size = v)
            .Property("Anchor", c => c.Anchor, (c, v) => c.Anchor = v)
            .Property("Dock", c => c.Dock, (c, v) => c.Dock = v)
            .Property("Enabled", c => c.Enabled, (c, v) => c.Enabled = v)
            .Property("IsVisible", c => c.IsVisible, (c, v) => c.IsVisible = v)
            .Property("TabStop", c => c.TabStop, (c, v) => c.TabStop = v)
            .Property("TabIndex", c => c.TabIndex, (c, v) => c.TabIndex = v)
            .Property("ErrorText", c => c.ErrorText, (c, v) => c.ErrorText = v)
            .Property("ToolTip", c => c.ToolTip, (c, v) => c.ToolTip = v)
            .Property("Margin", c => c.Margin, (c, v) => c.Margin = v)
            .Property("Cursor", c => c.Cursor, (c, v) => c.Cursor = v)
            .Property("Id", c => c.Id ?? "", (c, v) => c.Id = v)
            .Property("StyleClass", c => c.StyleClass, (c, v) => c.StyleClass = v);

        registry.Register(() => new Panel())
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v);

        registry.Register(() => new Window())
            .Property("Title", c => c.Title, (c, v) => c.Title = v)
            .Property("Icon", c => c.Icon, (c, v) => c.Icon = v)
            .Property("FontFile", c => c.FontFile, (c, v) => c.FontFile = v)
            .Property("ThemeMode", c => c.ThemeMode, (c, v) => c.ThemeMode = v)
            .Property("StylesheetFiles", c => c.StylesheetFiles, (c, v) => c.StylesheetFiles = v)
            .Property("TouchMode", c => c.TouchMode, (c, v) => c.TouchMode = v)
            .Property("Scale", c => c.Scale, (c, v) => c.Scale = v)
            .Property("FullScreen", c => c.FullScreen, (c, v) => c.FullScreen = v)
            .Property("Borderless", c => c.Borderless, (c, v) => c.Borderless = v)
            .Property("Display", c => c.Display, (c, v) => c.Display = v)
            .Event("PreviewKeyDown")
            .Event("Closing")
            .Event("Closed")
            .Event("DrawOverlay");

        registry.Register(() => new ScrollPanel());

        registry.Register(() => new Label()).AutoSized(c => c.AutoSize)
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("AutoSize", c => c.AutoSize, (c, v) => c.AutoSize = v)
            .Property("TextAlign", c => c.TextAlign, (c, v) => c.TextAlign = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v);

        registry.Register(() => new Button())
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("IsDefault", c => c.IsDefault, (c, v) => c.IsDefault = v)
            .Property("IsCancel", c => c.IsCancel, (c, v) => c.IsCancel = v)
            .Property("Image", c => c.Image, (c, v) => c.Image = v)
            .Event("Click");

        registry.Register(() => new CheckBox()).AutoSized()
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BoxColor", c => c.BoxColor, (c, v) => c.BoxColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("CheckColor", c => c.CheckColor, (c, v) => c.CheckColor = v)
            .Property("Checked", c => c.Checked, (c, v) => c.Checked = v)
            .Event("CheckedChanged");

        registry.Register(() => new ToggleSwitch());

        registry.Register(() => new TextBox())
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("SelectionColor", c => c.SelectionColor, (c, v) => c.SelectionColor = v)
            .Property("PlaceholderColor", c => c.PlaceholderColor, (c, v) => c.PlaceholderColor = v)
            .Property("PlaceholderText", c => c.PlaceholderText, (c, v) => c.PlaceholderText = v)
            .Property("Multiline", c => c.Multiline, (c, v) => c.Multiline = v)
            .Property("WordWrap", c => c.WordWrap, (c, v) => c.WordWrap = v)
            .Property("ReadOnly", c => c.ReadOnly, (c, v) => c.ReadOnly = v)
            .Property("MaxLength", c => c.MaxLength, (c, v) => c.MaxLength = v)
            .Property("KeyboardKind", c => c.KeyboardKind, (c, v) => c.KeyboardKind = v)
            .Event("TextChanged");

        registry.Register<ListControl>(null)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("RowHeight", c => c.RowHeight, (c, v) => c.RowHeight = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("SelectionColor", c => c.SelectionColor, (c, v) => c.SelectionColor = v)
            .Property("SelectedTextColor", c => c.SelectedTextColor, (c, v) => c.SelectedTextColor = v);

        registry.Register(() => new ListBox())
            .Property("Items", c => c.Items, (c, v) => ReplaceItems(c.Items, v))
            .Property("SelectedItem", c => c.SelectedItem ?? "", (c, v) => c.SelectedItem = v)
            .Property("SelectedIndex", c => c.SelectedIndex, (c, v) => c.SelectedIndex = v)
            .Event("SelectionChanged");

        registry.Register(() => new TreeView())
            .Property("Indent", c => c.Indent, (c, v) => c.Indent = v)
            .Event("SelectionChanged");

        registry.Register(() => new DataGrid())
            .Property("ReadOnly", c => c.ReadOnly, (c, v) => c.ReadOnly = v)
            .Property("SelectionMode", c => c.SelectionMode, (c, v) => c.SelectionMode = v)
            .Property("RowHeight", c => c.RowHeight, (c, v) => c.RowHeight = v)
            .Property("HeaderHeight", c => c.HeaderHeight, (c, v) => c.HeaderHeight = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("SelectionColor", c => c.SelectionColor, (c, v) => c.SelectionColor = v)
            .Property("SelectedTextColor", c => c.SelectedTextColor, (c, v) => c.SelectedTextColor = v)
            .Property("HeaderColor", c => c.HeaderColor, (c, v) => c.HeaderColor = v)
            .Property("GridLineColor", c => c.GridLineColor, (c, v) => c.GridLineColor = v)
            .Property("FilterText", c => c.FilterText, (c, v) => c.FilterText = v)
            .Event("SelectionChanged")
            .Event("CellValueChanged");

        registry.Register(() => new ComboBox())
            .Property("Items", c => c.Items, (c, v) => ReplaceItems(c.Items, v))
            .Property("SelectedItem", c => c.SelectedItem ?? "", (c, v) => c.SelectedItem = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("MaxDropDownItems", c => c.MaxDropDownItems, (c, v) => c.MaxDropDownItems = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("SelectedIndex", c => c.SelectedIndex, (c, v) => c.SelectedIndex = v)
            .Event("SelectionChanged");

        registry.Register(() => new MenuBar())
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("HighlightColor", c => c.HighlightColor, (c, v) => c.HighlightColor = v);

        registry.Register(() => new RadioButton()).AutoSized()
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("GroupName", c => c.GroupName, (c, v) => c.GroupName = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BoxColor", c => c.BoxColor, (c, v) => c.BoxColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("CheckColor", c => c.CheckColor, (c, v) => c.CheckColor = v)
            .Property("Checked", c => c.Checked, (c, v) => c.Checked = v)
            .Event("CheckedChanged");

        registry.Register(() => new Slider())
            .Property("Minimum", c => c.Minimum, (c, v) => c.Minimum = v)
            .Property("Maximum", c => c.Maximum, (c, v) => c.Maximum = v)
            .Property("Value", c => c.Value, (c, v) => c.Value = v)
            .Property("SmallChange", c => c.SmallChange, (c, v) => c.SmallChange = v)
            .Property("TrackColor", c => c.TrackColor, (c, v) => c.TrackColor = v)
            .Property("FillColor", c => c.FillColor, (c, v) => c.FillColor = v)
            .Property("ThumbColor", c => c.ThumbColor, (c, v) => c.ThumbColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Event("ValueChanged");

        registry.Register(() => new ProgressBar())
            .Property("Minimum", c => c.Minimum, (c, v) => c.Minimum = v)
            .Property("Maximum", c => c.Maximum, (c, v) => c.Maximum = v)
            .Property("Value", c => c.Value, (c, v) => c.Value = v)
            .Property("Indeterminate", c => c.Indeterminate, (c, v) => c.Indeterminate = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("FillColor", c => c.FillColor, (c, v) => c.FillColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v);

        registry.Register(() => new Throbber())
            .Property("FillColor", c => c.FillColor, (c, v) => c.FillColor = v);

        registry.Register(() => new NumericUpDown())
            .Property("Minimum", c => c.Minimum, (c, v) => c.Minimum = v)
            .Property("Maximum", c => c.Maximum, (c, v) => c.Maximum = v)
            .Property("Value", c => c.Value, (c, v) => c.Value = v)
            .Property("Increment", c => c.Increment, (c, v) => c.Increment = v)
            .Property("DecimalPlaces", c => c.DecimalPlaces, (c, v) => c.DecimalPlaces = v)
            .Property("Format", c => c.Format, (c, v) => c.Format = v)
            .Property("Culture", c => c.Culture, (c, v) => c.Culture = v)
            .Property("ShowButtons", c => c.ShowButtons, (c, v) => c.ShowButtons = v)
            .Property("ButtonColor", c => c.ButtonColor, (c, v) => c.ButtonColor = v)
            .Event("ValueChanged");

        registry.Register(() => new MaskedTextBox())
            .Property("Mask", c => c.Mask, (c, v) => c.Mask = v);

        registry.Register(() => new DatePicker())
            .Property("Format", c => c.Format, (c, v) => c.Format = v)
            .Property("Culture", c => c.Culture, (c, v) => c.Culture = v)
            .Property("ButtonColor", c => c.ButtonColor, (c, v) => c.ButtonColor = v)
            .Event("ValueChanged");

        registry.Register(() => new MonthCalendar())
            .Property("Culture", c => c.Culture, (c, v) => c.Culture = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("SelectionColor", c => c.SelectionColor, (c, v) => c.SelectionColor = v)
            .Property("SelectedTextColor", c => c.SelectedTextColor, (c, v) => c.SelectedTextColor = v)
            .Event("SelectedDateChanged")
            .Event("DateSelected");

        registry.Register(() => new Chart())
            .Property("Kind", c => c.Kind, (c, v) => c.Kind = v)
            .Property("Title", c => c.Title, (c, v) => c.Title = v)
            .Property("Values", c => c.Values, (c, v) => ReplaceItems(c.Values, v))
            .Property("Labels", c => c.Labels, (c, v) => ReplaceItems(c.Labels, v))
            .Property("Format", c => c.Format, (c, v) => c.Format = v)
            .Property("Culture", c => c.Culture, (c, v) => c.Culture = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("SeriesColor", c => c.SeriesColor, (c, v) => c.SeriesColor = v)
            .Property("GridLineColor", c => c.GridLineColor, (c, v) => c.GridLineColor = v);

        registry.Register(() => new OnScreenKeyboard())
            .Property("Layout", c => c.Layout, (c, v) => c.Layout = v)
            .Property("KeyHeight", c => c.KeyHeight, (c, v) => c.KeyHeight = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Property("KeyColor", c => c.KeyColor, (c, v) => c.KeyColor = v)
            .Property("HighlightColor", c => c.HighlightColor, (c, v) => c.HighlightColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v);

        registry.Register(() => new GroupBox())
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v);

        registry.Register(() => new Expander())
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("Expanded", c => c.Expanded, (c, v) => c.Expanded = v)
            .Property("HeaderHeight", c => c.HeaderHeight, (c, v) => c.HeaderHeight = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("HeaderColor", c => c.HeaderColor, (c, v) => c.HeaderColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Event("ExpandedChanged");

        registry.Register(() => new TabControl())
            .Property("TabPlacement", c => c.TabPlacement, (c, v) => c.TabPlacement = v)
            .Property("SelectedIndex", c => c.SelectedIndex, (c, v) => c.SelectedIndex = v)
            .Property("FontSize", c => c.FontSize, (c, v) => c.FontSize = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v)
            .Property("TabColor", c => c.TabColor, (c, v) => c.TabColor = v)
            .Property("SelectedTabColor", c => c.SelectedTabColor, (c, v) => c.SelectedTabColor = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Event("SelectedIndexChanged");

        registry.Register(() => new TabPage())
            .Property("Text", c => c.Text, (c, v) => c.Text = v)
            .Property("Image", c => c.Image, (c, v) => c.Image = v);

        registry.Register(() => new Splitter())
            .Property("MinSize", c => c.MinSize, (c, v) => c.MinSize = v)
            .Property("MinExtra", c => c.MinExtra, (c, v) => c.MinExtra = v)
            .Property("BackgroundColor", c => c.BackgroundColor, (c, v) => c.BackgroundColor = v)
            .Event("SplitterMoved");

        registry.Register(() => new SplitContainer())
            .Property("Orientation", c => c.Orientation, (c, v) => c.Orientation = v)
            .Property("SplitterDistance", c => c.SplitterDistance, (c, v) => c.SplitterDistance = v)
            .Property("SplitterWidth", c => c.SplitterWidth, (c, v) => c.SplitterWidth = v)
            .Property("Panel1MinSize", c => c.Panel1MinSize, (c, v) => c.Panel1MinSize = v)
            .Property("Panel2MinSize", c => c.Panel2MinSize, (c, v) => c.Panel2MinSize = v)
            .Property("FixedPanel", c => c.FixedPanel, (c, v) => c.FixedPanel = v)
            .Property("SplitterColor", c => c.SplitterColor, (c, v) => c.SplitterColor = v)
            .Event("SplitterMoved");

        registry.Register(() => new SplitterPanel());

        registry.Register<LayoutPanel>(null)
            .Property("Padding", c => c.Padding, (c, v) => c.Padding = v)
            .Property("AutoSize", c => c.AutoSize, (c, v) => c.AutoSize = v);

        registry.Register(() => new FlowPanel())
            .Property("FlowDirection", c => c.FlowDirection, (c, v) => c.FlowDirection = v)
            .Property("WrapContents", c => c.WrapContents, (c, v) => c.WrapContents = v)
            .Property("Spacing", c => c.Spacing, (c, v) => c.Spacing = v);

        registry.Register(() => new GridPanel())
            .Property("Columns", c => c.Columns, (c, v) => c.Columns = v)
            .Property("ColumnWidths", c => c.ColumnWidths, (c, v) => c.ColumnWidths = v)
            .Property("ColumnSpacing", c => c.ColumnSpacing, (c, v) => c.ColumnSpacing = v)
            .Property("RowSpacing", c => c.RowSpacing, (c, v) => c.RowSpacing = v);

        registry.Register(() => new ImageView())
            .Property("Source", c => c.Source, (c, v) => c.Source = v)
            .Property("Stretch", c => c.Stretch, (c, v) => c.Stretch = v)
            .Property("BorderColor", c => c.BorderColor, (c, v) => c.BorderColor = v)
            .Property("TextColor", c => c.TextColor, (c, v) => c.TextColor = v);

        return registry;
    }
}
