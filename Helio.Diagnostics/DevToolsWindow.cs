using System.Drawing;
using System.Numerics;
using System.Text;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Rendering;

namespace Helio.Diagnostics;

/// <summary>
/// Live control tree of another window, with the selected control's state, stylesheet values and properties.
/// Valid property text applies to the control as it is typed.
/// </summary>
public class DevToolsWindow : Window
{
    private const float RowHeight = 28;
    private const float LabelWidth = 150;
    // room for the vertical bar: anchoring in a ScrollPanel uses the full Size
    private const float BarRoom = 16;

    private static readonly ControlRegistry Registry = ControlRegistry.CreateDefault();

    private readonly TreeView _tree = new() { Size = new Vector2(280, 0), Dock = DockStyle.Left };
    private readonly Label _info = new() { Margin = 6, Dock = DockStyle.Top };
    private readonly ScrollPanel _properties = new() { Dock = DockStyle.Fill };
    private readonly List<(TextBox Box, Func<string> Read)> _rows = [];
    private List<Control> _shown = [];
    private bool _syncing;
    private bool _selectingNode;

    public DevToolsWindow(Window target)
    {
        Target = target;
        Title = $"Helio DevTools - {target.Title}";
        Size = new Vector2(820, 600);
        ThemeMode = ThemeMode.System;

        var details = new Panel { Dock = DockStyle.Fill };
        details.Add(_info);
        details.Add(_properties);

        Add(_tree);
        Add(new Splitter());
        Add(details);

        _tree.SelectionChanged += (_, _) =>
        {
            if (!_selectingNode)
                Select(_tree.SelectedNode?.Tag as Control);
        };

        Select(target);
    }

    public Window Target { get; }

    public Control? Selected { get; private set; }

    public void Select(Control? control)
    {
        Selected = control;
        SelectNode();

        foreach (var child in _properties.Children.ToArray())
            _properties.Remove(child);

        _rows.Clear();
        if (control is null)
            return;

        var chain = new List<ControlType>();
        for (var type = TypeOf(control); type is not null; type = type.BaseType)
            chain.Insert(0, type);

        foreach (var property in chain.SelectMany(type => type.Properties))
        {
            AddRow(property.Name, () => property.Format(control), text =>
            {
                if (!property.TryParse(text, out var value))
                    return false;

                property.SetValue(control, value);
                return true;
            });
        }
    }

    /// <summary>
    /// Outlines the selected control; the target window calls it at the end of its frame
    /// </summary>
    internal void DrawHighlight(IRenderContext ctx)
    {
        if (Selected is not { } control || control == Target || control.Root != Target)
            return;

        ctx.FillRect(control.AbsolutePosition, control.Size, Color.FromArgb(50, Color.DodgerBlue));
        ctx.DrawRect(control.AbsolutePosition, control.Size, Color.DodgerBlue);
    }

    // custom controls show the members of their nearest registered base
    private static ControlType? TypeOf(Control control)
    {
        for (var clr = control.GetType(); clr is not null; clr = clr.BaseType)
        {
            if (Registry.Find(clr.FullName!) is { } type)
                return type;
        }

        return null;
    }

    private void AddRow(string name, Func<string> read, Func<string, bool> write)
    {
        float y = _rows.Count * RowHeight + 4;
        _properties.Add(new Label { Text = name, Position = new Vector2(6, y + 5) });

        var box = new TextBox
        {
            Position = new Vector2(LabelWidth, y),
            Size = new Vector2(_properties.Size.X - LabelWidth - BarRoom, 24),
            Anchor = Anchor.Top | Anchor.Left | Anchor.Right,
            Text = read()
        };

        box.TextChanged += (_, _) =>
        {
            if (!_syncing)
                box.ErrorText = write(box.Text) ? "" : "Invalid value";
        };

        _properties.Add(box);
        _rows.Add((box, read));
    }

    // the target changes between frames; this window draws after any event, so it follows on every layout
    protected override void OnLayout(ITextMeasurer text)
    {
        if (Selected is not null && Selected.Root != Target)
            Select(null);

        var controls = Descendants(Target).ToList();
        if (!controls.SequenceEqual(_shown))
        {
            _shown = controls;
            RebuildTree();
        }

        _info.Text = Describe(Selected);

        // a box being typed in keeps the user's text
        _syncing = true;
        foreach (var (box, read) in _rows)
        {
            if (box.IsFocused)
                continue;

            box.Text = read();
            box.ErrorText = "";
        }
        _syncing = false;

        base.OnLayout(text);
    }

    private static string Describe(Control? control)
    {
        if (control is null)
            return "Nothing selected (Ctrl+Shift+C in the window picks the control under the mouse)";

        var text = new StringBuilder(control.GetType().FullName);
        if (control.Id is { Length: > 0 } id)
            text.Append($"  #{id}");
        if (control.StyleClass.Length > 0)
            text.Append($"  .{control.StyleClass.Replace(" ", " .")}");

        text.Append($"\nAt {LayoutValues.Format(control.AbsolutePosition)} in the window, size {LayoutValues.Format(control.Size)}");

        var states = new[] { (control.IsVisible, "visible"), (control.Enabled, "enabled"), (control.IsHovered, "hover"), (control.IsPressed, "pressed"), (control.IsFocused, "focused") };
        text.Append("\nStates: ").AppendJoin(", ", states.Where(x => x.Item1).Select(x => x.Item2));

        foreach (var (property, value) in control.StyleValues.OrderBy(x => x.Key))
            text.Append($"\nCSS {property}: {value}");

        return text.ToString();
    }

    private void RebuildTree()
    {
        var collapsed = Flatten(_tree.Nodes).Where(x => !x.IsExpanded).Select(x => x.Tag).ToHashSet();

        _selectingNode = true;
        _tree.Nodes.Clear();
        _tree.Nodes.Add(NodeFor(Target, collapsed));
        _selectingNode = false;
        SelectNode();
    }

    private static TreeNode NodeFor(Control control, HashSet<object?> collapsed)
    {
        var text = control.Id is { Length: > 0 } id ? $"{control.GetType().Name} #{id}" : control.GetType().Name;
        var node = new TreeNode(control.IsVisible ? text : $"{text} (hidden)")
        {
            Tag = control,
            IsExpanded = !collapsed.Contains(control)
        };

        if (control is Panel panel)
            node.Nodes.AddRange(panel.Children.Select(child => NodeFor(child, collapsed)));

        return node;
    }

    // shortcut: the tree doesn't scroll to a picked node; add when ListControl can scroll a row into view
    private void SelectNode()
    {
        var nodes = Flatten(_tree.Nodes).ToDictionary(x => x.Tag!);
        for (var parent = Selected?.Parent; parent is not null; parent = parent.Parent)
        {
            if (nodes.GetValueOrDefault(parent) is { } node)
                node.IsExpanded = true;
        }

        _selectingNode = true;
        _tree.SelectedNode = Selected is null ? null : nodes.GetValueOrDefault(Selected);
        _selectingNode = false;
    }

    internal static IEnumerable<Control> Descendants(Control control) =>
        control is Panel panel ? panel.Children.SelectMany(Descendants).Prepend(control) : [control];

    private static IEnumerable<TreeNode> Flatten(IEnumerable<TreeNode> nodes) => nodes.SelectMany(x => Flatten(x.Nodes).Prepend(x));
}
