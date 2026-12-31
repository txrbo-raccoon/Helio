using System.Drawing;
using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Rendering;

namespace Helio.Balloon;

/// <summary>
/// One Label + TextBox row per x:Name, property and event of the selected node, with a check box or a picker where the type has one.
/// Valid text applies as it is typed. Properties the layout sets have an accented name and a button that resets them.
/// </summary>
public class PropertyGrid : ScrollPanel
{
    private const float RowHeight = 28;
    private const float LabelWidth = 158;
    // room for the vertical bar: anchoring in a ScrollPanel uses the full Size
    private const float BarRoom = 16;

    private readonly List<(TextBox Box, Func<string> Read)> _rows = [];
    private readonly List<(CheckBox Box, Func<bool> Read)> _checks = [];
    private readonly List<(Label Name, Button Reset, Func<bool> IsSet)> _resets = [];
    private bool _syncing;

    public void Show(DesignCanvas canvas, LayoutNode? node)
    {
        foreach (var child in Children.ToArray())
            Remove(child);

        _rows.Clear();
        _checks.Clear();
        _resets.Clear();
        if (node is null)
            return;

        AddRow("x:Name", () => node.Name ?? "", text =>
        {
            text = text.Trim();
            if (text.Length > 0 && (!LayoutLoader.IsIdentifier(text) || canvas.Nodes().Any(x => x != node && x.Name == text)))
                return false;

            node.Name = text.Length > 0 ? text : null;
            // Id follows x:Name like in generated code, unless the layout sets it
            if (!node.SetProperties.Contains("Id"))
                node.Control.Id = node.Name;
            canvas.NotifyChanged();
            return true;
        });

        var chain = new List<ControlType>();
        for (var type = node.Type; type is not null; type = type.BaseType)
            chain.Insert(0, type);

        foreach (var property in chain.SelectMany(type => type.Properties))
        {
            // without a Size most controls are 0x0, too small to select, so it has no reset
            (Func<bool>, Action)? reset = property.Name == "Size" ? null :
                (() => node.SetProperties.Contains(property.Name) || node.Bindings.ContainsKey(property.Name), () => canvas.Reset(node, property.Name));

            // bindings show as their text; the designer never evaluates them
            AddRow(property.Name, () => node.Bindings.GetValueOrDefault(property.Name) ?? property.Format(node.Control), text =>
            {
                if (LayoutValues.IsBinding(text))
                {
                    if (!text.TrimEnd().EndsWith('}'))
                        return false;

                    canvas.SetBinding(node, property.Name, text);
                    return true;
                }

                if (!property.TryParse(text, out var value))
                    return false;

                canvas.SetProperty(node, property, value);
                return true;
            }, enabled: !(property.Name == "Size" && node.Type.SizesItself(node.Control)), editor: EditorFor(canvas, node, property), reset: reset);
        }

        foreach (var name in chain.SelectMany(type => type.Events))
        {
            AddRow(name, () => node.Events.GetValueOrDefault(name, ""), text =>
            {
                text = text.Trim();
                if (text.Length > 0 && !LayoutLoader.IsIdentifier(text))
                    return false;

                if (text.Length > 0)
                    node.Events[name] = text;
                else
                    node.Events.Remove(name);

                canvas.NotifyChanged();
                return true;
            });
        }
    }

    /// <summary>
    /// What a row has right of its text: a check box for bool, a drop-down for enums, colors, Anchor and Dock,
    /// a file browser for paths, nothing for the rest.
    /// The text stays, since any property can hold a binding.
    /// </summary>
    private Control? EditorFor(DesignCanvas canvas, LayoutNode node, LayoutProperty property)
    {
        void Set(object value) => canvas.SetProperty(node, property, value);

        if (property.ValueType == typeof(bool))
        {
            var check = new CheckBox { Checked = (bool)property.GetValue(node.Control)! };
            check.CheckedChanged += (_, _) =>
            {
                if (!_syncing)
                    Set(check.Checked);
            };
            _checks.Add((check, () => (bool)property.GetValue(node.Control)!));
            return check;
        }

        if (property.ValueType == typeof(Color))
        {
            var button = PickerButton(close => new ColorEditor((Color)property.GetValue(node.Control)!, color =>
            {
                Set(color);
                close();
            }));
            button.Swatch = () => (Color)property.GetValue(node.Control)!;
            return button;
        }

        if (property.Name == "Anchor")
            return PickerButton(_ => new AnchorEditor(node.Control.Anchor, anchor => Set(anchor)));

        if (property.Name == "Dock")
        {
            return PickerButton(close => new DockEditor(node.Control.Dock, dock =>
            {
                Set(dock);
                close();
            }));
        }

        if (property.ValueType == typeof(string))
        {
            switch (property.Name)
            {
                case "Icon" or "Image" or "Source":
                    return FileButton("Choose image", ImageExtensions, Set);
                case "FontFile":
                    return FileButton("Choose font", [".ttf", ".otf"], Set);
                case "StylesheetFiles":
                    // a list: the chosen file goes last, where it wins ties
                    return FileButton("Add stylesheet", [".css"], path =>
                    {
                        var files = ((string)property.GetValue(node.Control)!).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        Set(string.Join("; ", files.Where(x => x != path).Append(path)));
                    });
            }
        }

        return property.ValueType.IsEnum ? EnumButton(property, Set) : null;
    }

    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif"];

    private static Button FileButton(string title, string[] extensions, Action<string> chosen)
    {
        var button = new Button { Text = "...", TabStop = false };
        button.Click += (_, _) =>
        {
            if (button.Root is Window window)
                FileDialog.Show(window, save: false, Assets.BaseDirectory, path => chosen(LayoutPath(path)), title, extensions);
        };

        return button;
    }

    // relative inside the layout's folder, as it is next to the app; "../" wouldn't lead to the same file from the app's folder
    private static string LayoutPath(string path)
    {
        var relative = Path.GetRelativePath(Assets.BaseDirectory, path);
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    private static DropDownButton EnumButton(LayoutProperty property, Action<object> set)
    {
        var button = new DropDownButton();
        button.Click += (_, _) =>
        {
            var items = Enum.GetNames(property.ValueType).Select(name =>
            {
                var item = new MenuItem(name);
                item.Click += (_, _) =>
                {
                    if (property.TryParse(name, out var value))
                        set(value!);
                };
                return item;
            }).ToList();

            (button.Root as Window)?.ShowContextMenu(items, button.AbsolutePosition + new Vector2(0, button.Size.Y));
        };

        return button;
    }

    /// <param name="editor">Makes the popup; it gets a callback that closes it</param>
    private static DropDownButton PickerButton(Func<Action, Control> editor)
    {
        var button = new DropDownButton();
        Control? open = null;
        button.Click += (_, _) =>
        {
            if (button.Root is not Window window)
                return;

            // the button is the popup's owner, so a second click reaches it and closes the picker
            if (open is not null)
            {
                window.ClosePopup(open);
                return;
            }

            var popup = editor(() => window.ClosePopup(open!));
            open = popup;
            // right-aligned under the button, like a dropdown
            window.ShowPopup(popup, button.AbsolutePosition + new Vector2(button.Size.X - popup.Size.X, button.Size.Y),
                owner: button, closed: () => open = null);
        };

        return button;
    }

    private void AddRow(string name, Func<string> read, Func<string, bool> write, bool enabled = true, Control? editor = null,
        (Func<bool> IsSet, Action Run)? reset = null)
    {
        float y = _rows.Count * RowHeight + 4;
        var label = new Label { Text = name, Position = new Vector2(6, y + 5) };
        if (reset is { } r)
        {
            var clear = new Button { Text = "×", ToolTip = "Reset to default", TabStop = false, Position = new Vector2(LabelWidth - 20, y + 4), Size = new Vector2(16, 16) };
            clear.Click += (_, _) => r.Run();
            Add(clear);
            _resets.Add((label, clear, r.IsSet));
        }

        Add(label);

        float buttonWidth = editor is null ? 0 : 22;
        if (editor is not null)
        {
            // a check box sizes itself, so it is centered in the button's place by hand
            editor.Position = new Vector2(Size.X - BarRoom - buttonWidth, y) + (editor is CheckBox ? new Vector2(4, 5) : Vector2.Zero);
            editor.Size = editor is CheckBox ? new Vector2(14) : new Vector2(buttonWidth, 24);
            editor.Anchor = Anchor.Top | Anchor.Right;
            Add(editor);
        }

        var box = new TextBox
        {
            Position = new Vector2(LabelWidth, y),
            Size = new Vector2(Size.X - LabelWidth - BarRoom - buttonWidth, 24),
            Anchor = Anchor.Top | Anchor.Left | Anchor.Right,
            Enabled = enabled,
            Text = read()
        };

        box.TextChanged += (_, _) =>
        {
            if (!_syncing)
                box.StyleClass = write(box.Text) ? "" : "invalid";
        };

        Add(box);
        _rows.Add((box, read));
    }

    // values also change from the canvas; a box being typed in keeps the user's text
    protected override void OnLayout(ITextMeasurer text)
    {
        base.OnLayout(text);

        _syncing = true;
        foreach (var (box, read) in _rows)
        {
            if (box.IsFocused)
                continue;

            box.Text = read();
            box.StyleClass = "";
        }

        foreach (var (box, read) in _checks)
            box.Checked = read();
        _syncing = false;

        foreach (var (name, clear, isSet) in _resets)
        {
            clear.IsVisible = isSet();
            name.StyleClass = clear.IsVisible ? "set" : "";
        }
    }
}
