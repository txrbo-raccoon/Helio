using System.Drawing;
using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Rendering;

namespace Helio.Balloon;

/// <summary>
/// Shows the edited layout and owns every change to it: selection, placing, moving, resizing, deleting.
/// Designed controls never receive input.
/// </summary>
public class DesignCanvas : ScrollPanel
{
    private const float RootInset = 16;
    private const float HandleSize = 7;

    private static readonly Color SelectionColor = Color.FromArgb(0, 120, 215);

    // keeps the root off the canvas edge; a Window ignores its own Position when hosted
    private readonly Panel _host = new() { Position = new Vector2(RootInset) };

    private LayoutDocument? _document;
    private LayoutNode? _selected;

    private enum Drag { None, Move, Resize, Scroll, Splitter }

    private Drag _drag;
    // handle being dragged, each axis 0 = near edge, 0.5 = none, 1 = far edge
    private Vector2 _handle;
    private Vector2 _dragStart;
    private Vector2 _startPosition;
    private Vector2 _startSize;
    private float _startDistance;

    public LayoutDocument? Document
    {
        get => _document;
        set
        {
            if (_document is not null)
                _host.Remove(_document.Root.Control);

            _document = value;
            if (value is not null)
            {
                if (_host.Parent is null)
                    Add(_host);
                _host.Add(value.Root.Control);
            }

            Selected = value?.Root;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    // a control on a hidden tab page can't be seen or picked, so selecting it brings its pages forward
    private static void RevealTabs(Control? control)
    {
        for (; control is not null; control = control.Parent)
        {
            if (control is TabPage page && page.Parent is TabControl tabs)
                tabs.SelectedIndex = tabs.Pages.ToList().IndexOf(page);
        }
    }

    public LayoutNode? Selected
    {
        get => _selected;
        set
        {
            if (_selected == value)
                return;

            _selected = value;
            RevealTabs(value?.Control);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Types the canvas creates on its own, such as a split container's panels
    /// </summary>
    public ControlRegistry? Registry { get; set; }

    /// <summary>
    /// Type placed by the next click, cleared once placed
    /// </summary>
    public ControlType? Tool { get; set; }

    public event EventHandler? SelectionChanged;

    /// <summary>
    /// Raised after any change to the document: structure, properties, names or handlers
    /// </summary>
    public event EventHandler? Changed;

    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Raised with the message when an edit couldn't be done, such as placing a frame whose file is gone or broken
    /// </summary>
    public event EventHandler<string>? Failed;

    public void SetProperty(LayoutNode node, LayoutProperty property, object? value)
    {
        property.SetValue(node.Control, value);
        node.SetProperties.Add(property.Name);
        node.Bindings.Remove(property.Name);

        if (property.Name == "Size")
            MarkAnchored(node);

        NotifyChanged();
    }

    /// <summary>
    /// Stores a <c>{Binding ...}</c> as text in place of a value; the designed control keeps what it shows
    /// </summary>
    public void SetBinding(LayoutNode node, string property, string binding)
    {
        node.Bindings[property] = binding.Trim();
        node.SetProperties.Remove(property);
        NotifyChanged();
    }

    /// <summary>
    /// Takes the property out of the layout, value or binding, so the control goes back to its default or its stylesheet's value
    /// </summary>
    // shortcut: a set property can't be unset on the control, so the whole document is loaded again, which expands the hierarchy; add per-property clearing if that gets slow
    public void Reset(LayoutNode node, string property)
    {
        if (_document is null || Registry is null)
            return;

        // undocking first gives back the bounds from before docking, which are saved instead of the docked ones
        if (property == "Dock")
            node.Control.Dock = DockStyle.None;

        int index = Nodes().ToList().IndexOf(node);
        bool wasSet = node.SetProperties.Remove(property);
        node.Bindings.Remove(property, out var binding);

        try
        {
            Document = LayoutLoader.Load(LayoutWriter.Write(_document), Registry);
        }
        catch (LayoutException ex)
        {
            if (wasSet)
                node.SetProperties.Add(property);
            if (binding is not null)
                node.Bindings[property] = binding;
            Failed?.Invoke(this, $"Could not reset {property}: {ex.Message}");
            return;
        }

        Selected = Nodes().ElementAt(index);
    }

    public void Delete(LayoutNode node)
    {
        // a split container always keeps its two panels
        if (_document is null || node == _document.Root || node.Control is SplitterPanel || FindParent(_document.Root, node) is not { } parent)
            return;

        ((Panel)parent.Control).Remove(node.Control);
        parent.Children.Remove(node);

        if (Selected == node)
            Selected = parent;

        NotifyChanged();
    }

    public void BringToFront(LayoutNode node) => Reorder(node, toFront: true);

    public void SendToBack(LayoutNode node) => Reorder(node, toFront: false);

    // the node list is the saved XML order, so it moves together with the control
    private void Reorder(LayoutNode node, bool toFront)
    {
        if (_document is null || FindParent(_document.Root, node) is not { } parent)
            return;

        parent.Children.Remove(node);
        if (toFront)
        {
            parent.Children.Add(node);
            node.Control.BringToFront();
        }
        else
        {
            parent.Children.Insert(0, node);
            node.Control.SendToBack();
        }

        NotifyChanged();
    }

    /// <summary>
    /// Every node of the document, depth first
    /// </summary>
    public IEnumerable<LayoutNode> Nodes() => _document is null ? [] : Walk(_document.Root);

    private static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    private static LayoutNode? FindParent(LayoutNode root, LayoutNode node) =>
        root.Children.Contains(node) ? root : root.Children.Select(child => FindParent(child, node)).FirstOrDefault(x => x is not null);

    // the generator sets properties before Add, so anything anchoring moved or stretched must be saved explicitly
    private static void MarkAnchored(LayoutNode node)
    {
        foreach (var child in node.Children)
        {
            var anchor = child.Control.Anchor;
            if (anchor == (Anchor.Top | Anchor.Left))
                continue;

            child.SetProperties.Add("Position");

            if ((anchor & (Anchor.Left | Anchor.Right)) == (Anchor.Left | Anchor.Right) || (anchor & (Anchor.Top | Anchor.Bottom)) == (Anchor.Top | Anchor.Bottom))
            {
                child.SetProperties.Add("Size");
                MarkAnchored(child);
            }
        }
    }

    // designed controls are inert: every press inside the canvas is the canvas's
    public override Control? HitTest(Vector2 point) => IsVisible && Enabled && Contains(point) ? this : null;

    /// <summary>
    /// Deepest visible node under the point
    /// </summary>
    public LayoutNode? Pick(Vector2 point)
    {
        if (_document is null || !_document.Root.Control.Contains(point))
            return null;

        var node = _document.Root;
        while (node.Children.LastOrDefault(child => child.Control.IsVisible && child.Control.Contains(point)) is { } child)
            node = child;

        return node;
    }

    private IEnumerable<(Vector2 Handle, Vector2 Position)> Handles(LayoutNode node)
    {
        if (node.Type.SizesItself(node.Control) || IsPlacedByParent(node.Control))
            yield break;

        var pos = node.Control.AbsolutePosition;
        var size = node.Control.Size;
        bool isRoot = node == _document?.Root;

        foreach (var x in new[] { 0f, 0.5f, 1f })
        foreach (var y in new[] { 0f, 0.5f, 1f })
        {
            // the root sits at the host origin, so only its far edges move
            if ((x, y) == (0.5f, 0.5f) || (isRoot && (x == 0 || y == 0)) || !IsFreeEdge(node.Control.Dock, x, y))
                continue;

            var handle = new Vector2(x, y);
            yield return (handle, pos + size * handle - new Vector2(HandleSize / 2));
        }
    }

    // tab pages and split panels get their bounds from their container
    private static bool IsPlacedByParent(Control control) =>
        control is TabPage { Parent: TabControl } or SplitterPanel { Parent: SplitContainer };

    // layout panels position their children; their size still matters, so they keep their handles
    private static bool IsPositionedByParent(Control control) => IsPlacedByParent(control) || control.Parent is LayoutPanel;

    // like the WinForms designer, a docked control only resizes on the edge that faces its free side
    private static bool IsFreeEdge(DockStyle dock, float x, float y) => dock switch
    {
        DockStyle.None => true,
        DockStyle.Top => (x, y) == (0.5f, 1f),
        DockStyle.Bottom => (x, y) == (0.5f, 0f),
        DockStyle.Left => (x, y) == (1f, 0.5f),
        DockStyle.Right => (x, y) == (0f, 0.5f),
        _ => false
    };

    protected override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button == MouseButton.Right)
        {
            ShowContextMenu(position);
            return;
        }

        if (button != MouseButton.Left)
            return;

        var local = position - AbsolutePosition;
        if (local.X >= ClientSize.X || local.Y >= ClientSize.Y)
        {
            _drag = Drag.Scroll;
            base.OnMouseDown(position, button);
            return;
        }

        if (Tool is { } tool)
        {
            // cleared first, so Changed listeners see the tool as used
            Tool = null;
            Place(tool, position);
            return;
        }

        if (_selected is not null)
        {
            foreach (var (handle, handlePos) in Handles(_selected))
            {
                if (position.X >= handlePos.X && position.Y >= handlePos.Y && position.X < handlePos.X + HandleSize && position.Y < handlePos.Y + HandleSize)
                {
                    StartDrag(Drag.Resize, handle, position);
                    return;
                }
            }
        }

        Selected = Pick(position);

        // a click on a tab header switches pages; it's design-time view state, not saved
        if (_selected?.Control is TabControl tabControl && !tabControl.ScrollTabsAt(position) && tabControl.TabAt(position) is >= 0 and var tab)
            tabControl.SelectedIndex = tab;

        // dragging a split container's bar changes SplitterDistance, which is saved
        if (_selected?.Control is SplitContainer split && split.IsOnSplitter(position))
        {
            _drag = Drag.Splitter;
            _dragStart = position;
            _startDistance = split.SplitterDistance;
            return;
        }

        // the parent places docked controls, tab pages and split panels, so they can't be dragged
        if (_selected is not null && _selected != _document!.Root && _selected.Control.Dock == DockStyle.None && !IsPositionedByParent(_selected.Control))
            StartDrag(Drag.Move, default, position);
    }

    private void ShowContextMenu(Vector2 position)
    {
        Selected = Pick(position);
        if (_selected is not { } node || Root is not Window window)
            return;

        bool isRoot = node == _document!.Root;
        window.ShowContextMenu([
            Command("Bring to Front", () => BringToFront(node), !isRoot),
            Command("Send to Back", () => SendToBack(node), !isRoot),
            new MenuItem("-"),
            Command("Delete", () => Delete(node), !isRoot)
        ], position);
    }

    private static MenuItem Command(string text, Action action, bool enabled)
    {
        var item = new MenuItem(text) { Enabled = enabled };
        item.Click += (_, _) => action();
        return item;
    }

    private void StartDrag(Drag drag, Vector2 handle, Vector2 position)
    {
        _drag = drag;
        _handle = handle;
        _dragStart = position;
        _startPosition = _selected!.Control.Position;
        _startSize = _selected.Control.Size;
    }

    protected override void OnMouseMove(Vector2 position)
    {
        if (_drag == Drag.Scroll)
        {
            base.OnMouseMove(position);
            return;
        }

        if (_drag == Drag.None || _selected is null)
            return;

        var delta = position - _dragStart;
        var control = _selected.Control;

        if (_drag == Drag.Splitter && control is SplitContainer split)
        {
            float along = split.Orientation == Orientation.Vertical ? delta.X : delta.Y;
            SetProperty(_selected, _selected.Type.FindProperty("SplitterDistance")!, _startDistance + along);
            return;
        }

        if (_drag == Drag.Move)
        {
            control.Position = _startPosition + delta;
            _selected.SetProperties.Add("Position");
            NotifyChanged();
            return;
        }

        // near edge: move by delta and shrink by it; far edge: grow by it
        var near = new Vector2(_handle.X == 0 ? 1 : 0, _handle.Y == 0 ? 1 : 0);
        var far = new Vector2(_handle.X == 1 ? 1 : 0, _handle.Y == 1 ? 1 : 0);
        var size = Vector2.Max(_startSize + delta * far - delta * near, Vector2.Zero);

        control.Position = _startPosition + (_startSize - size) * near;
        if (near != Vector2.Zero)
            _selected.SetProperties.Add("Position");

        SetProperty(_selected, _selected.Type.FindProperty("Size")!, size);
    }

    protected override void OnMouseUp(Vector2 position, MouseButton button)
    {
        if (_drag == Drag.Scroll)
            base.OnMouseUp(position, button);

        _drag = Drag.None;
    }

    protected override void OnKeyDown(Key key)
    {
        if (key == Key.Delete && _selected is not null)
            Delete(_selected);
    }

    private void Place(ControlType type, Vector2 position)
    {
        var parent = Pick(position);
        if (parent is null)
            return;

        // walk up to the nearest container
        while (!parent.Type.CanHaveChildren)
            parent = FindParent(_document!.Root, parent)!;

        // controls dropped on a tab control's header or border go into its selected page
        if (parent.Control is TabControl { SelectedPage: { } page } && type.ClrType != typeof(TabPage))
            parent = parent.Children.First(x => x.Control == page);

        Control control;
        try
        {
            control = type.Create!();
        }
        catch (Exception ex) when (ex is LayoutException or IOException or UnauthorizedAccessException)
        {
            Failed?.Invoke(this, $"Could not place: {ex.Message}");
            return;
        }

        var node = new LayoutNode(control, type);
        ((Panel)parent.Control).Add(node.Control);
        parent.Children.Add(node);

        // the tab control places and sizes its pages itself
        if (node.Control is not TabPage || parent.Control is not TabControl)
        {
            // Position is relative to the parent's content origin, which only the added control can tell; layout panels ignore it
            if (parent.Control is not LayoutPanel)
                SetProperty(node, node.Type.FindProperty("Position")!, position - node.Control.AbsolutePosition);
            // a frame keeps the size its own layout gives it
            if (!type.SizesItself(node.Control))
                SetProperty(node, node.Type.FindProperty("Size")!, type.IsFrame && node.Control.Size != Vector2.Zero ? node.Control.Size : DefaultSize(node.Control));
        }

        if (!type.IsFrame && node.Type.FindProperty("Text") is { } text)
            SetProperty(node, text, node.Control is TabPage ? $"Page {parent.Children.Count}" : type.Name);

        // a split container is only usable with its two panels, as in WinForms
        if (!type.IsFrame && node.Control is SplitContainer split && Registry?.Find("Helio.Controls.SplitterPanel") is { } panelType)
        {
            for (int i = 0; i < 2; i++)
            {
                var panel = new LayoutNode(panelType.Create!(), panelType);
                split.Add(panel.Control);
                node.Children.Add(panel);
            }

            NotifyChanged();
        }

        Selected = node;
    }

    private static Vector2 DefaultSize(Control control) => control switch
    {
        TabControl or SplitContainer or DataGrid or Chart => new(300, 200),
        Splitter => new(4, 4),
        GroupBox or Panel => new(200, 120),
        ImageView => new(100, 100),
        ListControl => new(150, 120),
        Slider or ProgressBar => new(150, 24),
        Throbber => new(32, 32),
        NumericUpDown => new(100, 26),
        DatePicker => new(130, 26),
        MonthCalendar => control.Size,
        _ => new(100, 30)
    };

    protected override void OnLayout(ITextMeasurer text)
    {
        base.OnLayout(text);

        if (_document?.Root.Control is { } root)
            _host.Size = (root is Window ? Vector2.Zero : root.Position) + root.Size;
    }

    protected override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);

        if (_selected is null || !_selected.Control.IsVisible)
            return;

        ctx.PushClip(AbsolutePosition, ClientSize);
        ctx.DrawRect(_selected.Control.AbsolutePosition - Vector2.One, _selected.Control.Size + new Vector2(2), SelectionColor);

        foreach (var (_, handlePos) in Handles(_selected))
        {
            ctx.FillRect(handlePos, new Vector2(HandleSize), Color.White);
            ctx.DrawRect(handlePos, new Vector2(HandleSize), SelectionColor);
        }

        ctx.PopClip();
    }
}
