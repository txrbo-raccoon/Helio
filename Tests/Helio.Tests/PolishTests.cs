using System.Globalization;
using System.Numerics;
using Helio.Controls;
using Helio.Tests.Layouts;

namespace Helio.Tests;

public class PolishTests
{
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };

    private FakeRenderContext Frame()
    {
        var ctx = new FakeRenderContext();
        _window.Draw(ctx);
        return ctx;
    }

    [Fact]
    public void ToolTip_ShowsAfterResting_AndHidesOnPress()
    {
        _window.Add(new Button { Position = new(10, 10), Size = new(100, 30), ToolTip = "Guardar\nCtrl+S" });
        _window.HandleMouseMove(new(20, 20));
        Assert.True(_window.IsAnimating);

        _window.Update(0.3f);
        Assert.DoesNotContain(Frame().Texts, x => x.Text == "Guardar");

        _window.Update(0.3f);
        var texts = Frame().Texts;
        Assert.Contains(texts, x => x.Text == "Guardar");
        Assert.Contains(texts, x => x.Text == "Ctrl+S");
        Assert.False(_window.IsAnimating);

        _window.HandleMouseDown(new(20, 20), MouseButton.Left);
        _window.HandleMouseUp(new(20, 20), MouseButton.Left);
        _window.Update(1);
        Assert.DoesNotContain(Frame().Texts, x => x.Text == "Guardar");

        // leaving and coming back starts over
        _window.HandleMouseMove(new(300, 200));
        _window.HandleMouseMove(new(20, 20));
        _window.Update(0.6f);
        Assert.Contains(Frame().Texts, x => x.Text == "Guardar");
    }

    [Fact]
    public void CurrentCursor_ComesFromTheControl_ThenItsParents()
    {
        var box = new TextBox { Position = new(10, 50), Size = new(100, 26) };
        var number = new NumericUpDown { Position = new(10, 90), Size = new(100, 26) };
        var link = new Panel { Position = new(200, 10), Size = new(100, 50), Cursor = CursorShape.Hand };
        link.Add(new Label { Text = "Ver más" });
        var grid = new DataGrid { Position = new(10, 150), Size = new(300, 100) };
        grid.Columns.Add(new DataGridTextColumn { Header = "A", Width = 100 });
        _window.Add(box);
        _window.Add(number);
        _window.Add(link);
        _window.Add(grid);
        _window.PerformLayout();

        (Vector2 Point, CursorShape Cursor)[] cases =
        [
            (new(20, 60), CursorShape.IBeam),
            (new(105, 100), CursorShape.Arrow), // spin buttons
            (new(205, 15), CursorShape.Hand), // the label asks its panel
            (new(110, 160), CursorShape.SizeWE), // header edge
            (new(50, 200), CursorShape.Arrow)
        ];
        foreach (var (point, cursor) in cases)
        {
            _window.HandleMouseMove(point);
            Assert.Equal(cursor, _window.CurrentCursor);
        }
    }

    [Fact]
    public void Margin_IsKeptByLayoutPanelsAndDocking()
    {
        var flow = new FlowPanel { Size = new(200, 100), Spacing = 0 };
        var a = new Button { Size = new(50, 20), Margin = 5 };
        var b = new Button { Size = new(50, 20), Margin = 5 };
        flow.Add(a);
        flow.Add(b);

        var grid = new GridPanel { Position = new(0, 100), Size = new(200, 100), ColumnSpacing = 0, RowSpacing = 0 };
        var cell = new TextBox { Size = new(10, 20), Margin = 4 };
        grid.Add(cell);

        var dock = new Panel { Position = new(200, 0), Size = new(200, 100) };
        var top = new Panel { Size = new(10, 20), Margin = 3, Dock = DockStyle.Top };
        var fill = new Panel { Dock = DockStyle.Fill };
        dock.Add(top);
        dock.Add(fill);

        _window.Add(flow);
        _window.Add(grid);
        _window.Add(dock);
        _window.PerformLayout();

        Assert.Equal((new Vector2(5, 5), new Vector2(65, 5)), (a.Position, b.Position));
        Assert.Equal((new Vector2(4, 4), 92f), (cell.Position, cell.Size.X));
        Assert.Equal((new Vector2(3, 3), new Vector2(194, 20)), (top.Position, top.Size));
        Assert.Equal((new Vector2(0, 26), new Vector2(200, 74)), (fill.Position, fill.Size));
    }

    [Fact]
    public void AutoSize_FitsLayoutPanelsToTheirChildren()
    {
        var stack = new FlowPanel { AutoSize = true, WrapContents = false, Padding = 2, Spacing = 4, Size = new(10, 10) };
        for (int i = 0; i < 3; i++)
            stack.Add(new Button { Size = new(50, 20) });

        var form = new GridPanel { AutoSize = true, Columns = 2, Padding = 2, RowSpacing = 4, Position = new(0, 100), Size = new(200, 10) };
        for (int i = 0; i < 3; i++)
            form.Add(new TextBox { Size = new(10, 20) });

        _window.Add(stack);
        _window.Add(form);
        _window.PerformLayout();

        Assert.Equal(new Vector2(2 + 3 * 50 + 2 * 4 + 2, 24), stack.Size);
        Assert.Equal(new Vector2(200, 2 + 20 + 4 + 20 + 2), form.Size);
    }

    [Fact]
    public void Chart_DrawsNiceAxisSteps_BarsAndLines()
    {
        var window = new BindingWindow { TextMeasurer = new FakeRenderContext() };
        Assert.Equal([120m, 80m, 150m], window.Sales.Values);
        window.Model.Sales.Add(10);
        Assert.Equal(10m, window.Sales.Values[^1]);
        Assert.Equal([3m, 5.5m], window.FixedChart.Values);

        window.Sales.Culture = "en-US";
        var ctx = new FakeRenderContext();
        window.Draw(ctx);
        // 0..150 in steps of 50, then the month labels
        foreach (var text in new[] { "0", "50", "100", "150", "Ene", "Mar" })
            Assert.Contains(ctx.Texts, x => x.Text == text);

        // the line chart joins its two points once
        Assert.Single(ctx.Lines);
    }

    [Fact]
    public void ShowModal_OwnsTheDialog()
    {
        var host = new RecordingHost();
        _window.Host = host;
        var dialog = new Window();
        _window.ShowModal(dialog);

        Assert.Same(dialog, Assert.Single(host.Opened));
        Assert.Same(_window, dialog.Owner);
        Assert.True(dialog.IsModal);
    }

    private sealed class RecordingHost : IWindowHost
    {
        public List<Window> Opened { get; } = [];
        public void Open(Window window) => Opened.Add(window);
        public void Close(Window window) {}
    }
}

// Localization is static: these share a collection with the other tests that change global state
[Collection("Assets")]
public class LocalizationTests
{
    [Fact]
    public void Loc_FollowsTheCultureChain_AndUpdatesLayoutsLive()
    {
        var previous = Localization.Culture;
        var file = Path.GetTempFileName();
        try
        {
            Localization.Add("", "Greeting", "Hello");
            Localization.Add("es", "Greeting", "Hola");
            Localization.Culture = CultureInfo.GetCultureInfo("es-ES");

            var window = new BindingWindow();
            Assert.Equal("Hola", window.Greeting.Text);

            Localization.Culture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal("Hello", window.Greeting.Text);
            Assert.Equal("Missing.Key", Localization.Get("Missing.Key"));

            File.WriteAllText(file, "# comment\nBye = Adiós\nTwo = Uno\\nDos\n");
            Localization.Load("es", file);
            Localization.Culture = CultureInfo.GetCultureInfo("es-MX");
            Assert.Equal(("Adiós", "Uno\nDos"), (Localization.Get("Bye"), Localization.Get("Two")));
        }
        finally
        {
            Localization.Culture = previous;
            File.Delete(file);
        }
    }

    [Fact]
    public void FontFile_DrawsWindowText_AndHostedWindowGivesTheHostsFontBack()
    {
        var font = Path.GetFullPath("canvas-font.ttf");
        var host = new Window { Size = new(400, 300), FontFile = "" };
        var hosted = new Window { Size = new(200, 100), FontFile = font };
        hosted.Add(new Label { Text = "inner" });
        host.Add(hosted);
        host.Add(new Label { Text = "outer", Position = new(0, 150) });

        var ctx = new FakeRenderContext();
        host.Draw(ctx);

        Assert.Equal(font, ctx.TextFonts[ctx.Texts.FindIndex(x => x.Text == "inner")]);
        Assert.Equal("", ctx.TextFonts[ctx.Texts.FindIndex(x => x.Text == "outer")]);
        Assert.Equal("", ctx.FontFile);
    }
}
