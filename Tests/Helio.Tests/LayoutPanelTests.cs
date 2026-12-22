using System.Drawing;
using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;

namespace Helio.Tests;

// Assets.BaseDirectory is static, so tests that change it must not run in parallel
[Collection("Assets")]
public class LayoutPanelTests
{
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };

    private static Button[] Buttons(Panel panel, int count, Vector2 size)
    {
        var buttons = Enumerable.Range(0, count).Select(_ => new Button { Size = size, Position = new(999, 999) }).ToArray();
        foreach (var button in buttons)
            panel.Add(button);

        return buttons;
    }

    [Fact]
    public void FlowPanel_WrapsRows_AndIgnoresChildPositions()
    {
        var flow = new FlowPanel { Size = new(200, 100), Padding = 5, Spacing = 10 };
        var buttons = Buttons(flow, 4, new(50, 20));
        buttons[2].IsVisible = false;
        _window.Add(flow);
        _window.PerformLayout();

        // 5 + 50 + 10 + 50 = 115, then the third visible one needs 175 + 50 > 195 and wraps
        Assert.Equal(new Vector2(5, 5), buttons[0].Position);
        Assert.Equal(new Vector2(65, 5), buttons[1].Position);
        Assert.Equal(new Vector2(125, 5), buttons[3].Position);

        flow.Size = new(150, 100);
        Assert.Equal(new Vector2(5, 35), buttons[3].Position);
    }

    [Fact]
    public void FlowPanel_WithoutWrapping_IsAStack_InEitherDirection()
    {
        var row = new FlowPanel { Size = new(100, 40), WrapContents = false };
        var inRow = Buttons(row, 3, new(50, 20));
        var column = new FlowPanel { Size = new(40, 100), FlowDirection = FlowDirection.TopDown, Position = new(0, 50) };
        var inColumn = Buttons(column, 2, new(30, 20));
        _window.Add(row);
        _window.Add(column);
        _window.PerformLayout();

        Assert.Equal(new Vector2(108, 0), inRow[2].Position);
        Assert.Equal(new Vector2(0, 24), inColumn[1].Position);
    }

    [Fact]
    public void GridPanel_FillsEqualColumns_RowByRow()
    {
        var grid = new GridPanel { Size = new(210, 200), Columns = 2, ColumnSpacing = 10, RowSpacing = 6, Padding = 5 };
        var label = new Label { Text = "Name" };
        var box = new TextBox { Size = new(10, 26) };
        var tall = new Panel { Size = new(10, 40) };
        grid.Add(label);
        grid.Add(box);
        grid.Add(tall);
        _window.Add(grid);
        _window.PerformLayout();

        // (210 - 10 - 10) / 2 = 95 wide columns; the first row is 26 tall
        Assert.Equal((new Vector2(5, 5), 95f), (label.Position, label.Size.X));
        Assert.Equal((new Vector2(110, 5), new Vector2(95, 26)), (box.Position, box.Size));
        Assert.Equal(new Vector2(5, 37), tall.Position);
    }

    [Fact]
    public void LayoutPanels_IgnoreChildAnchors_WhenResized()
    {
        var grid = new GridPanel { Size = new(200, 100), Columns = 1 };
        var stretchy = new Panel { Size = new(10, 30), Anchor = Anchor.All };
        grid.Add(stretchy);
        _window.Add(grid);
        _window.PerformLayout();

        grid.Size = new(300, 400);

        Assert.Equal(new Vector2(300, 30), stretchy.Size);
    }

    [Fact]
    public void StylesheetFiles_LoadRelativeToAssets_AndReportFailures()
    {
        var dir = Directory.CreateTempSubdirectory("helio-css-");
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "a.css"), "Button { background-color: Red; } Label { color: Red; }");
            File.WriteAllText(Path.Combine(dir.FullName, "b.css"), "Label { color: Blue; }");
            File.WriteAllText(Path.Combine(dir.FullName, "bad.css"), "Label {");
            Assets.BaseDirectory = dir.FullName;

            var button = new Button();
            var label = new Label();
            _window.Add(button);
            _window.Add(label);
            _window.StylesheetFiles = "a.css; b.css;bad.css;missing.css";
            // sheets added in code still come last
            _window.Stylesheets.Add(Controls.Styling.Stylesheet.Parse("Button { color: Green; }"));
            _window.PerformLayout();

            Assert.Equal(Color.Red, button.BackgroundColor);
            Assert.Equal(Color.Blue, label.TextColor);
            Assert.Equal(Color.Green, button.TextColor);
            Assert.Equal(2, _window.StylesheetErrors.Count);
            Assert.StartsWith("bad.css", _window.StylesheetErrors[0]);

            // loaded layouts (designer canvas, preview) get the same styles
            var loaded = (Window)LayoutLoader.Load("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' StylesheetFiles='b.css'><Label /></Window>",
                ControlRegistry.CreateDefault()).Root.Control;
            loaded.TextMeasurer = new FakeRenderContext();
            loaded.PerformLayout();
            Assert.Equal(Color.Blue, ((Label)loaded.Children[0]).TextColor);
        }
        finally
        {
            Assets.BaseDirectory = AppContext.BaseDirectory;
            dir.Delete(recursive: true);
        }
    }
}
