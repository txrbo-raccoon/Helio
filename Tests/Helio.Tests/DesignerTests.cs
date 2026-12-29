using System.Drawing;
using System.Numerics;
using Helio.Balloon;
using Helio.Controls;
using Helio.Controls.Layout;

namespace Helio.Tests;

public class DesignerTests
{
    private const string Xml = """
        <Window xmlns="urn:helio:ui" xmlns:x="urn:helio:x" x:Class="T.W" Size="400,300" Position="900,900">
            <Button x:Name="ok" Text="OK" Position="10,10" Size="100,30" />
            <Panel x:Name="box" Position="50,100" Size="200,100">
                <Label Text="corner" Position="150,80" Anchor="Bottom,Right" />
            </Panel>
        </Window>
        """;

    private readonly ControlRegistry _registry = ControlRegistry.CreateDefault();
    private readonly Window _window = new() { Size = new(800, 600), TextMeasurer = new FakeRenderContext() };
    private readonly DesignCanvas _canvas = new() { Size = new(800, 600) };
    private readonly LayoutNode _ok;
    private readonly LayoutNode _box;

    // the root sits at the canvas margin
    private static readonly Vector2 Origin = new(16, 16);

    public DesignerTests()
    {
        _window.Add(_canvas);
        _canvas.Document = LayoutLoader.Load(Xml, _registry);
        _ok = _canvas.Document.Root.Children[0];
        _box = _canvas.Document.Root.Children[1];
        Frame();
    }

    private void Frame() => _window.Draw(new FakeRenderContext());

    private void Drag(Vector2 from, Vector2 to)
    {
        _window.HandleMouseMove(from);
        _window.HandleMouseDown(from, MouseButton.Left);
        _window.HandleMouseMove(to);
        _window.HandleMouseUp(to, MouseButton.Left);
    }

    private void Click(Vector2 point) => Drag(point, point);

    [Fact]
    public void HostedWindow_IgnoresItsScreenPosition()
    {
        Assert.Equal(Origin, _canvas.Document!.Root.Control.AbsolutePosition);
        Assert.Equal(Origin + new Vector2(10, 10), _ok.Control.AbsolutePosition);
    }

    [Fact]
    public void Click_SelectsWithoutPressingTheDesignedControl()
    {
        int clicks = 0;
        ((Button)_ok.Control).Click += (_, _) => clicks++;

        Click(Origin + new Vector2(20, 20));

        Assert.Same(_ok, _canvas.Selected);
        Assert.Equal(0, clicks);

        Click(Origin + new Vector2(55, 105));
        Assert.Same(_box, _canvas.Selected);
    }

    [Fact]
    public void Drag_MovesTheSelection_AndMarksPositionAsSet()
    {
        Drag(Origin + new Vector2(20, 20), Origin + new Vector2(30, 40));

        Assert.Equal(new Vector2(20, 30), _ok.Control.Position);
        Assert.Contains("Position", _ok.SetProperties);
    }

    [Fact]
    public void FarCornerHandle_Resizes()
    {
        Click(Origin + new Vector2(20, 20));
        var corner = Origin + new Vector2(110, 40);

        Drag(corner, corner + new Vector2(10, 5));

        Assert.Equal(new Vector2(10, 10), _ok.Control.Position);
        Assert.Equal(new Vector2(110, 35), _ok.Control.Size);
    }

    [Fact]
    public void NearCornerHandle_MovesAndShrinks()
    {
        Click(Origin + new Vector2(20, 20));
        var corner = Origin + new Vector2(10, 10);

        Drag(corner, corner + new Vector2(5, 5));

        Assert.Equal(new Vector2(15, 15), _ok.Control.Position);
        Assert.Equal(new Vector2(95, 25), _ok.Control.Size);
    }

    [Fact]
    public void ResizingAContainer_SavesWhatAnchoringMoved()
    {
        var label = _box.Children[0];
        _canvas.SetProperty(_box, _box.Type.FindProperty("Size")!, new Vector2(220, 110));

        Assert.Equal(new Vector2(170, 90), label.Control.Position);
        Assert.Contains("Position", label.SetProperties);

        var saved = LayoutLoader.Load(LayoutWriter.Write(_canvas.Document!), _registry);
        Assert.Equal(new Vector2(170, 90), saved.Root.Children[1].Children[0].Control.Position);
    }

    [Fact]
    public void Tool_PlacesInTheContainerUnderTheClick_ThenClears()
    {
        _canvas.Tool = _registry.Find("Helio.Controls.Button");

        Click(Origin + new Vector2(60, 110));

        var placed = Assert.Single(_box.Children, x => x.Control is Button);
        Assert.Same(placed, _canvas.Selected);
        Assert.Equal(new Vector2(10, 10), placed.Control.Position);
        Assert.Equal("Button", ((Button)placed.Control).Text);
        Assert.Null(_canvas.Tool);
    }

    [Fact]
    public void Tabs_TakeDroppedControlsIntoTheSelectedPage_AndSelectionRevealsHiddenPages()
    {
        var tabs = new TabControl();
        var tabsNode = new LayoutNode(tabs, _registry.Find("Helio.Controls.TabControl")!);
        ((Panel)_canvas.Document!.Root.Control).Add(tabs);
        _canvas.Document.Root.Children.Add(tabsNode);
        _canvas.SetProperty(tabsNode, tabsNode.Type.FindProperty("Position")!, new Vector2(100, 150));
        _canvas.SetProperty(tabsNode, tabsNode.Type.FindProperty("Size")!, new Vector2(250, 120));

        var pageType = _registry.Find("Helio.Controls.TabPage");
        _canvas.Tool = pageType;
        Click(Origin + new Vector2(110, 160));
        _canvas.Tool = pageType;
        Click(Origin + new Vector2(110, 160));
        Frame();

        Assert.Equal(["Page 1", "Page 2"], tabs.Pages.Select(p => p.Text));
        Assert.DoesNotContain("Position", tabsNode.Children[0].SetProperties);

        // header "Page 1" is 6 * 8 + 24 = 72 wide: click "Page 2", then drop a button on the tab control's border
        Click(Origin + new Vector2(100 + 80, 160));
        Assert.Equal(1, tabs.SelectedIndex);

        _canvas.Tool = _registry.Find("Helio.Controls.Button");
        Click(Origin + new Vector2(100 + 249, 150 + 119));
        Frame();
        var placed = Assert.Single(tabsNode.Children[1].Children);

        _canvas.Selected = tabsNode.Children[0];
        Assert.Equal(0, tabs.SelectedIndex);
        _canvas.Selected = placed;
        Assert.Equal(1, tabs.SelectedIndex);
    }

    private static T Editor<T>(PropertyGrid grid, string name) where T : Control
    {
        var children = grid.Children.ToList();
        return Assert.IsType<T>(children[children.FindIndex(c => c is Label { Text: var text } && text == name) + 1]);
    }

    private (PropertyGrid Grid, Func<string, DropDownButton> Button) ShowGrid(LayoutNode node)
    {
        var grid = new PropertyGrid { Position = new(500, 0), Size = new(300, 600) };
        _window.Add(grid);
        grid.Show(_canvas, node);
        Frame();

        // each row is a Label, then its editor if it has one, then the TextBox
        return (grid, name => Editor<DropDownButton>(grid, name));
    }

    private static Vector2 Center(Control control) => control.AbsolutePosition + control.Size / 2;

    [Fact]
    public void DockPicker_DocksTheControl_AndClosesItself()
    {
        var (_, button) = ShowGrid(_ok);
        var dock = button("Dock");

        Click(Center(dock));
        Assert.True(_window.HasPopups);

        // the 120 px picker is right-aligned under the 22 px button; its Top zone is the first row
        var picker = dock.AbsolutePosition + new Vector2(dock.Size.X - 120, dock.Size.Y);
        Click(picker + new Vector2(60, 15));
        Frame();

        Assert.False(_window.HasPopups);
        Assert.Equal(DockStyle.Top, _ok.Control.Dock);
        Assert.Contains("Dock", _ok.SetProperties);
        Assert.Equal(new Vector2(400, 30), _ok.Control.Size);
    }

    [Fact]
    public void BoolRow_HasACheckBox_ThatReplacesABinding_AndFollowsTheControl()
    {
        _canvas.SetBinding(_ok, "Enabled", "{Binding CanSave}");
        var (grid, _) = ShowGrid(_ok);
        var check = Editor<CheckBox>(grid, "Enabled");
        Assert.True(check.Checked);
        Assert.Contains("Enabled", _ok.Bindings.Keys); // showing the row changes nothing

        Click(Center(check));
        Assert.False(_ok.Control.Enabled);
        Assert.Contains("Enabled", _ok.SetProperties);
        Assert.Empty(_ok.Bindings);

        _ok.Control.Enabled = true;
        Frame();
        Assert.True(check.Checked);
    }

    [Fact]
    public void EnumRow_DropsDownItsNames()
    {
        var (_, button) = ShowGrid(_ok);
        Click(Center(button("Cursor")));
        Assert.True(_window.HasPopups);

        _window.HandleKeyDown(Key.Down);
        _window.HandleKeyDown(Key.Down);
        _window.HandleKeyDown(Key.Enter);

        Assert.False(_window.HasPopups);
        Assert.Contains("Cursor", _ok.SetProperties);
        Assert.NotEqual(CursorShape.Default, _ok.Control.Cursor);
    }

    [Fact]
    public void ColorRow_PicksANamedColor()
    {
        var (_, button) = ShowGrid(_ok);
        var color = button("TextColor");
        Click(Center(color));

        var size = new ColorEditor(Color.Red, _ => {}).Size;
        var picker = Vector2.Min(color.AbsolutePosition + new Vector2(color.Size.X - size.X, color.Size.Y), _window.Size - size);
        Click(picker + new Vector2(4 + 18 * 3 + 9, 4 + 18 * 5 + 9));

        Assert.False(_window.HasPopups);
        var picked = ((Button)_ok.Control).TextColor;
        Assert.True(picked.IsNamedColor);
        Assert.Contains($"TextColor=\"{picked.Name}\"", LayoutWriter.Write(_canvas.Document!));
    }

    [Fact]
    public void Reset_TakesThePropertyOutOfTheLayout_AndKeepsTheSelection()
    {
        _canvas.Registry = _registry;
        _canvas.Selected = _ok;
        _canvas.SetProperty(_ok, _ok.Type.FindProperty("TextColor")!, Color.Red);
        _canvas.SetBinding(_ok, "Enabled", "{Binding CanSave}");
        var (grid, _) = ShowGrid(_ok);

        // the reset button is right before the name, only shown for what the layout sets
        Button Reset(string name)
        {
            var children = grid.Children.ToList();
            return Assert.IsType<Button>(children[children.FindIndex(c => c is Label { Text: var text } && text == name) - 1]);
        }

        Assert.False(Reset("BackgroundColor").IsVisible);
        Click(Center(Reset("TextColor")));

        var node = _canvas.Selected!;
        Assert.Equal("ok", node.Name);
        Assert.DoesNotContain("TextColor", LayoutWriter.Write(_canvas.Document!));
        Frame();
        Assert.NotEqual(Color.Red, ((Button)node.Control).TextColor);

        _canvas.Reset(node, "Enabled");
        Assert.DoesNotContain("Enabled", LayoutWriter.Write(_canvas.Document!));
    }

    [Fact]
    public void ResettingDock_GivesBackTheBoundsFromBeforeDocking()
    {
        _canvas.Registry = _registry;
        _canvas.SetProperty(_ok, _ok.Type.FindProperty("Dock")!, DockStyle.Top);
        Frame();

        _canvas.Reset(_ok, "Dock");
        Assert.Equal((new Vector2(10, 10), new Vector2(100, 30)), (_canvas.Selected!.Control.Position, _canvas.Selected.Control.Size));
    }

    [Fact]
    public void AnchorPicker_TogglesEdges_AndStaysOpen()
    {
        var (_, button) = ShowGrid(_ok);
        var anchor = button("Anchor");

        Click(Center(anchor));
        var picker = anchor.AbsolutePosition + new Vector2(anchor.Size.X - 120, anchor.Size.Y);
        Click(picker + new Vector2(60, 95)); // bottom bar
        Click(picker + new Vector2(10, 60)); // left bar: off

        Assert.Equal(Anchor.Top | Anchor.Bottom, _ok.Control.Anchor);
        Assert.True(_window.HasPopups);

        // the button toggles the picker
        Click(Center(anchor));
        Assert.False(_window.HasPopups);
    }

    [Fact]
    public void DockedControls_OnlyResizeFromTheirFreeEdge_AndDontMove()
    {
        _canvas.SetProperty(_ok, _ok.Type.FindProperty("Dock")!, DockStyle.Top);
        Frame();
        Click(Origin + new Vector2(20, 10));
        Assert.Same(_ok, _canvas.Selected);

        // dragging the body does nothing
        Drag(Origin + new Vector2(20, 10), Origin + new Vector2(60, 80));
        Assert.Equal(Vector2.Zero, _ok.Control.Position);

        // the top-left handle is gone, the bottom-middle one resizes the height
        Drag(Origin, Origin + new Vector2(30, 30));
        Assert.Equal(new Vector2(400, 30), _ok.Control.Size);

        Drag(Origin + new Vector2(200, 30), Origin + new Vector2(200, 50));
        Frame();
        Assert.Equal(new Vector2(400, 50), _ok.Control.Size);
    }

    [Fact]
    public void ZOrder_MovesTheControlAndItsSavedPosition_ButNeverTheRoot()
    {
        var root = _canvas.Document!.Root;

        _canvas.BringToFront(_ok);
        Assert.Equal([_box, _ok], root.Children);
        Assert.Same(_ok.Control, ((Panel)root.Control).Children[^1]);

        var saved = LayoutWriter.Write(_canvas.Document);
        Assert.True(saved.IndexOf("x:Name=\"box\"", StringComparison.Ordinal) < saved.IndexOf("x:Name=\"ok\"", StringComparison.Ordinal));

        _canvas.SendToBack(_ok);
        Assert.Equal([_ok, _box], root.Children);

        _canvas.SendToBack(root);
        Assert.Same(_canvas.Document.Root, root);
    }

    [Fact]
    public void RightClick_SelectsAndOpensTheContextMenu()
    {
        var point = Origin + new Vector2(55, 105);
        _window.HandleMouseMove(point);
        _window.HandleMouseDown(point, MouseButton.Right);
        _window.HandleMouseUp(point, MouseButton.Right);

        Assert.Same(_box, _canvas.Selected);
        Assert.True(_window.HasPopups);

        // rows of 24 from y = 1: "Bring to Front", then "Send to Back"
        Click(point + new Vector2(10, 1 + 24 + 12));

        Assert.False(_window.HasPopups);
        Assert.Same(_box, _canvas.Document!.Root.Children[0]);
    }

    [Fact]
    public void SplitContainers_ComeWithTwoPanels_AndTheirBarDragsTheSavedDistance()
    {
        _canvas.Registry = _registry;
        _canvas.Tool = _registry.Find("Helio.Controls.SplitContainer");
        Click(Origin + new Vector2(260, 10));
        Frame();

        var splitNode = Assert.Single(_canvas.Document!.Root.Children, x => x.Control is SplitContainer);
        var split = (SplitContainer)splitNode.Control;
        Assert.Equal(2, splitNode.Children.Count);
        Assert.All(splitNode.Children, x => Assert.IsType<SplitterPanel>(x.Control));

        // panels can't be deleted, moved or resized by hand
        _canvas.Delete(splitNode.Children[0]);
        Assert.Equal(2, splitNode.Children.Count);

        // the bar sits at SplitterDistance = 100 from the container's left edge
        _canvas.Selected = splitNode;
        var bar = split.AbsolutePosition + new Vector2(102, 50);
        Drag(bar, bar + new Vector2(40, 0));

        Assert.Equal(140, split.SplitterDistance);
        Assert.Contains("SplitterDistance", splitNode.SetProperties);
        Assert.Contains("SplitterDistance=\"140\"", LayoutWriter.Write(_canvas.Document));
    }

    [Fact]
    public void LayoutPanels_TakeDroppedControlsInOrder_WithoutPositions()
    {
        var flowType = _registry.Find("Helio.Controls.FlowPanel")!;
        _canvas.Tool = flowType;
        Click(Origin + new Vector2(260, 10));
        Frame();
        var flowNode = Assert.Single(_canvas.Document!.Root.Children, x => x.Control is FlowPanel);

        _canvas.Tool = _registry.Find("Helio.Controls.Button");
        Click(Origin + new Vector2(300, 60));
        _canvas.Tool = _registry.Find("Helio.Controls.Button");
        Click(Origin + new Vector2(270, 20));
        Frame();

        Assert.Equal(2, flowNode.Children.Count);
        Assert.All(flowNode.Children, x => Assert.DoesNotContain("Position", x.SetProperties));
        // two 100 px buttons and the 4 px gap overflow the 200 px panel, so the second one wraps
        Assert.Equal(new Vector2(0, 34), flowNode.Children[1].Control.Position);

        // children can't be dragged around: the panel decides where they go
        var second = flowNode.Children[1].Control;
        var at = second.AbsolutePosition + new Vector2(5, 5);
        Drag(at, at + new Vector2(0, 40));
        Frame();
        Assert.Same(flowNode.Children[1], _canvas.Selected);
        Assert.Equal(new Vector2(0, 34), second.Position);
    }

    private sealed class FakeHost : IWindowHost
    {
        public List<Window> Opened { get; } = [];
        public List<Window> Closed { get; } = [];
        public void Open(Window window) => Opened.Add(window);
        public void Close(Window window) => Closed.Add(window);
    }

    [Fact]
    public void Preview_OpensAFreshCopyOfWhatWouldBeSaved_ReplacingTheLastOne()
    {
        var designer = new DesignerWindow(null) { TextMeasurer = new FakeRenderContext() };
        var host = new FakeHost();
        designer.Host = host;
        var root = designer.Canvas.Document!.Root;
        designer.Canvas.SetProperty(root, root.Type.FindProperty("Title")!, "Demo");

        designer.Preview();
        var first = Assert.Single(host.Opened);
        Assert.NotSame(root.Control, first);
        Assert.Equal("Preview - Demo", first.Title);
        first.Host = host;

        designer.Preview();
        Assert.Equal(2, host.Opened.Count);
        Assert.Equal([first], host.Closed);
    }

    [Fact]
    public void DeleteKey_RemovesTheSelection_ButNotTheRoot()
    {
        Click(Origin + new Vector2(20, 20));
        _window.HandleKeyDown(Key.Delete);

        Assert.DoesNotContain(_ok, _canvas.Document!.Root.Children);
        Assert.Null(_ok.Control.Parent);
        Assert.Same(_canvas.Document.Root, _canvas.Selected);

        _window.HandleKeyDown(Key.Delete);
        Assert.NotNull(_canvas.Document.Root.Control.Parent);
    }

    [Fact]
    public void PropertyGrid_AppliesValidTextAndFlagsInvalidText()
    {
        var grid = new PropertyGrid { Size = new(300, 600) };
        _window.Add(grid);
        grid.Show(_canvas, _ok);

        var boxes = grid.Children.OfType<TextBox>().ToList();
        var labels = grid.Children.OfType<Label>().Select(x => x.Text).ToList();
        TextBox Row(string name) => boxes[labels.IndexOf(name)];

        Row("Text").Text = "Accept";
        Assert.Equal("Accept", ((Button)_ok.Control).Text);

        Row("Size").Text = "big";
        Assert.Equal(new Vector2(100, 30), _ok.Control.Size);
        Assert.NotEqual(Color.Black, Row("Size").TextColor);

        Row("x:Name").Text = "box";
        Assert.Equal("ok", _ok.Name);

        Row("Click").Text = "OnAccept";
        Assert.Equal("OnAccept", _ok.Events["Click"]);

        // unfocused rows follow changes made on the canvas
        _ok.Control.Position = new(1, 2);
        Frame();
        Assert.Equal("1,2", Row("Position").Text);
        Assert.Equal("100,30", Row("Size").Text);
    }

    [Fact]
    public void Bindings_AreStoredAsText_AndAValueReplacesThem()
    {
        var text = _ok.Type.FindProperty("Text")!;
        _canvas.SetBinding(_ok, "Text", " {Binding Model.Caption} ");
        Assert.Equal("{Binding Model.Caption}", _ok.Bindings["Text"]);
        Assert.Equal("OK", ((Button)_ok.Control).Text);
        Assert.Contains("Text=\"{Binding Model.Caption}\"", LayoutWriter.Write(_canvas.Document!));

        _canvas.SetProperty(_ok, text, "Aceptar");
        Assert.Empty(_ok.Bindings);
        Assert.Contains("Text=\"Aceptar\"", LayoutWriter.Write(_canvas.Document!));
    }
}
