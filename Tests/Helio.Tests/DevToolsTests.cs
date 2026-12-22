using Helio.Controls;
using Helio.Diagnostics;

namespace Helio.Tests;

public class DevToolsTests
{
    private readonly Window _target = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };
    private readonly Button _button = new() { Id = "ok", Text = "OK", Position = new(10, 10), Size = new(80, 30) };

    public DevToolsTests() => _target.Add(_button);

    private static IEnumerable<Control> Descendants(Control control) =>
        control is Panel panel ? panel.Children.SelectMany(Descendants).Prepend(control) : [control];

    private static IEnumerable<TreeNode> Flatten(IEnumerable<TreeNode> nodes) => nodes.SelectMany(x => Flatten(x.Nodes).Prepend(x));

    private static TextBox Row(DevToolsWindow tools, string name)
    {
        var controls = Descendants(tools).ToList();
        int label = controls.FindIndex(x => x is Label { Text: var text } && text == name);
        return (TextBox)controls[label + 1];
    }

    [Fact]
    public void Property_rows_edit_the_selected_control()
    {
        var tools = new DevToolsWindow(_target);
        tools.Select(_button);

        Row(tools, "Text").Text = "Cancel";
        Assert.Equal("Cancel", _button.Text);

        var size = Row(tools, "Size");
        size.Text = "not a size";
        Assert.Equal(new(80, 30), _button.Size);
        Assert.NotEmpty(size.ErrorText);
    }

    [Fact]
    public void Tree_follows_the_target_and_drops_a_removed_selection()
    {
        var tools = new DevToolsWindow(_target);
        tools.Select(_button);

        _target.Add(new Label { Id = "added" });
        _target.Remove(_button);
        tools.Draw(new FakeRenderContext());

        var tree = Descendants(tools).OfType<TreeView>().Single();
        var texts = Flatten(tree.Nodes).Select(x => x.Text).ToList();
        Assert.Contains("Label #added", texts);
        Assert.DoesNotContain("Button #ok", texts);
        Assert.Null(tools.Selected);
    }

#if DEBUG
    private sealed class RecordingHost : IWindowHost
    {
        public List<Window> Opened { get; } = [];
        public void Open(Window window) => Opened.Add(window);
        public void Close(Window window) {}
    }

    [Fact]
    public void F12_opens_the_tools_and_ctrl_shift_c_picks_and_outlines_the_hovered_control()
    {
        var host = new RecordingHost();
        _target.Host = host;
        DevTools.Attach(_target);

        _target.HandleKeyDown(Key.F12);
        var tools = Assert.IsType<DevToolsWindow>(Assert.Single(host.Opened));

        var before = new FakeRenderContext();
        _target.Draw(before);

        _target.HandleMouseMove(new(20, 20));
        _target.HandleKeyDown(Key.C, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Same(_button, tools.Selected);

        var after = new FakeRenderContext();
        _target.Draw(after);
        Assert.Equal(before.Calls + 2, after.Calls);
    }
#endif
}
