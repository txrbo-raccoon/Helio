using System.Drawing;
using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Rendering;

namespace Helio.Balloon;

/// <summary>
/// One Label + TextBox row per x:Name, property and event of the selected node. Valid text applies as it is typed.
/// </summary>
public class PropertyGrid : ScrollPanel
{
    private const float RowHeight = 28;
    private const float LabelWidth = 150;
    // room for the vertical bar: anchoring in a ScrollPanel uses the full Size
    private const float BarRoom = 16;

    private readonly List<(TextBox Box, Func<string> Read)> _rows = [];
    private bool _syncing;

    public void Show(DesignCanvas canvas, LayoutNode? node)
    {
        foreach (var child in Children.ToArray())
            Remove(child);

        _rows.Clear();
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
            }, enabled: !(property.Name == "Size" && node.Type.SizesItself(node.Control)), editor: EditorFor(canvas, node, property));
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
    /// WinForms-like picker popup for Anchor and Dock; it gets a callback that closes it
    /// </summary>
    private static Func<Action, Control>? EditorFor(DesignCanvas canvas, LayoutNode node, LayoutProperty property) => property.Name switch
    {
        "Anchor" => close => new AnchorEditor(node.Control.Anchor, anchor => canvas.SetProperty(node, property, anchor)),
        "Dock" => close => new DockEditor(node.Control.Dock, dock =>
        {
            canvas.SetProperty(node, property, dock);
            close();
        }),
        _ => null
    };

    private void AddRow(string name, Func<string> read, Func<string, bool> write, bool enabled = true, Func<Action, Control>? editor = null)
    {
        float y = _rows.Count * RowHeight + 4;
        Add(new Label { Text = name, Position = new Vector2(6, y + 5) });

        float buttonWidth = editor is null ? 0 : 22;
        if (editor is not null)
        {
            var button = new DropDownButton
            {
                Position = new Vector2(Size.X - BarRoom - buttonWidth, y),
                Size = new Vector2(buttonWidth, 24),
                Anchor = Anchor.Top | Anchor.Right
            };

            Control? open = null;
            button.Click += (_, _) =>
            {
                if (Root is not Window window)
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

            Add(button);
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
        _syncing = false;
    }
}
