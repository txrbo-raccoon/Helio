using Helio.Controls;

namespace Helio.Tests;

public class ListTests
{
    private readonly Window _window = new() { Size = new(400, 300) };

    private void Click(float x, float y)
    {
        _window.HandleMouseDown(new(x, y), MouseButton.Left);
        _window.HandleMouseUp(new(x, y), MouseButton.Left);
    }

    [Fact]
    public void ListBox_SelectsByClickAndKeys()
    {
        var list = new ListBox { Size = new(100, 66) }; // 3 rows of 22
        list.Items.AddRange(["a", "b", "c", "d", "e"]);
        _window.Add(list);

        int changes = 0;
        list.SelectionChanged += (_, _) => changes++;

        Click(10, 30);
        Assert.Equal(1, list.SelectedIndex);
        Assert.Equal("b", list.SelectedItem);
        Assert.True(list.IsFocused);

        _window.HandleKeyDown(Key.Down);
        _window.HandleKeyDown(Key.Down);
        _window.HandleKeyDown(Key.Down);
        Assert.Equal(4, list.SelectedIndex);

        _window.HandleKeyDown(Key.Down);
        Assert.Equal(4, list.SelectedIndex);

        _window.HandleKeyDown(Key.Home);
        Assert.Equal(0, list.SelectedIndex);
        Assert.Equal(5, changes);
    }

    [Fact]
    public void ListBox_KeyboardSelectionScrollsIntoView()
    {
        var list = new ListBox { Size = new(100, 66) };
        list.Items.AddRange(["a", "b", "c", "d", "e"]);
        _window.Add(list);
        _window.Focus(list);

        _window.HandleKeyDown(Key.End);

        // row 4 (88..110) visible in a 66px viewport means rows from 44 on: the first drawn is "c"
        var ctx = new FakeRenderContext();
        list.Draw(ctx);
        Assert.Equal(["c", "d", "e"], ctx.Texts.Select(t => t.Text));
    }

    [Fact]
    public void ListBox_ClickBelowItems_KeepsSelection()
    {
        var list = new ListBox { Size = new(100, 200) };
        list.Items.Add("only");
        _window.Add(list);

        Click(10, 5);
        Click(10, 150);

        Assert.Equal(0, list.SelectedIndex);
    }

    [Fact]
    public void ListBox_RemovedSelectedItem_ReadsAsNoSelection()
    {
        var list = new ListBox();
        list.Items.AddRange(["a", "b"]);
        list.SelectedIndex = 1;

        list.Items.RemoveAt(1);

        Assert.Equal(-1, list.SelectedIndex);
        Assert.Null(list.SelectedItem);
    }

    private static TreeView BuildTree(out TreeNode root, out TreeNode child, out TreeNode leaf)
    {
        root = new TreeNode("Window");
        child = new TreeNode("Panel");
        leaf = new TreeNode("Button");
        child.Nodes.Add(leaf);
        root.Nodes.Add(child);
        root.Nodes.Add(new TreeNode("Label"));

        var tree = new TreeView { Size = new(200, 200) };
        tree.Nodes.Add(root);
        return tree;
    }

    [Fact]
    public void TreeView_DrawsExpandedNodesIndented()
    {
        var tree = BuildTree(out _, out var child, out _);
        _window.Add(tree);

        var ctx = new FakeRenderContext();
        tree.Draw(ctx);
        Assert.Equal(["Window", "Panel", "Button", "Label"], ctx.Texts.Select(t => t.Text));
        Assert.True(ctx.Texts[2].Position.X > ctx.Texts[1].Position.X);

        child.IsExpanded = false;
        ctx = new FakeRenderContext();
        tree.Draw(ctx);
        Assert.Equal(["Window", "Panel", "Label"], ctx.Texts.Select(t => t.Text));
    }

    [Fact]
    public void TreeView_ExpanderClickToggles_TextClickSelects()
    {
        var tree = BuildTree(out _, out var child, out _);
        _window.Add(tree);

        // row 1 is "Panel" at depth 1: its expander spans x 16..32
        Click(20, 30);
        Assert.False(child.IsExpanded);
        Assert.Null(tree.SelectedNode);

        Click(80, 30);
        Assert.Same(child, tree.SelectedNode);
    }

    [Fact]
    public void TreeView_ArrowKeysNavigateCollapseAndGoToParent()
    {
        var tree = BuildTree(out var root, out var child, out var leaf);
        _window.Add(tree);
        _window.Focus(tree);
        tree.SelectedNode = leaf;

        _window.HandleKeyDown(Key.Left); // leaf has no children: go to parent
        Assert.Same(child, tree.SelectedNode);

        _window.HandleKeyDown(Key.Left); // expanded parent: collapse
        Assert.False(child.IsExpanded);
        Assert.Same(child, tree.SelectedNode);

        _window.HandleKeyDown(Key.Down); // leaf is hidden now, next is "Label"
        Assert.Equal("Label", tree.SelectedNode!.Text);

        _window.HandleKeyDown(Key.Home);
        Assert.Same(root, tree.SelectedNode);
    }
}
