using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class DockTests
{
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };

    private T Add<T>(T control) where T : Control
    {
        _window.Add(control);
        return control;
    }

    [Fact]
    public void ChildrenDockInOrder_AndFillTakesTheRest()
    {
        var top = Add(new Panel { Size = new(10, 30), Dock = DockStyle.Top });
        var bottom = Add(new Panel { Size = new(10, 20), Dock = DockStyle.Bottom });
        var left = Add(new Panel { Size = new(50, 10), Dock = DockStyle.Left });
        var right = Add(new Panel { Size = new(60, 10), Dock = DockStyle.Right });
        var fill = Add(new Panel { Dock = DockStyle.Fill });
        var free = Add(new Panel { Position = new(5, 5), Size = new(10, 10) });

        _window.PerformLayout();

        Assert.Equal((new Vector2(0, 0), new Vector2(400, 30)), (top.Position, top.Size));
        Assert.Equal((new Vector2(0, 280), new Vector2(400, 20)), (bottom.Position, bottom.Size));
        Assert.Equal((new Vector2(0, 30), new Vector2(50, 250)), (left.Position, left.Size));
        Assert.Equal((new Vector2(340, 30), new Vector2(60, 250)), (right.Position, right.Size));
        Assert.Equal((new Vector2(50, 30), new Vector2(290, 250)), (fill.Position, fill.Size));
        Assert.Equal(new Vector2(5, 5), free.Position);
    }

    [Fact]
    public void ZOrder_ChangesDrawingHitTestingAndDockingOrder()
    {
        var first = Add(new Panel { Size = new(10, 30), Dock = DockStyle.Top });
        var second = Add(new Panel { Size = new(10, 50), Dock = DockStyle.Top });
        _window.PerformLayout();
        Assert.Equal(new Vector2(0, 30), second.Position);
        Assert.Same(second, _window.HitTest(new(5, 40)));

        // the back docks first, against the edge
        second.SendToBack();
        _window.PerformLayout();
        Assert.Equal([second, first], _window.Children);
        Assert.Equal(Vector2.Zero, second.Position);
        Assert.Equal(new Vector2(0, 50), first.Position);

        var overlay = Add(new Panel { Size = new(400, 300) });
        overlay.SendToBack();
        second.BringToFront();
        Assert.Equal([overlay, first, second], _window.Children);
        Assert.Same(second, _window.HitTest(new(5, 5)));
    }

    private void Drag(Vector2 from, Vector2 to)
    {
        _window.HandleMouseMove(from);
        _window.HandleMouseDown(from, MouseButton.Left);
        _window.HandleMouseMove(to);
        _window.HandleMouseUp(to, MouseButton.Left);
    }

    [Fact]
    public void Splitter_ResizesThePanelDockedBeforeIt_WithinItsLimits()
    {
        var side = Add(new Panel { Size = new(100, 10), Dock = DockStyle.Left });
        var splitter = Add(new Splitter { MinSize = 40, MinExtra = 50 });
        var fill = Add(new Panel { Dock = DockStyle.Fill });
        int moved = 0;
        splitter.SplitterMoved += (_, _) => moved++;
        _window.PerformLayout();

        Assert.Same(side, splitter.Target);
        Assert.Equal((new Vector2(100, 0), new Vector2(4, 300)), (splitter.Position, splitter.Size));

        Drag(new(102, 50), new(152, 50));
        Assert.Equal(150, side.Size.X);
        Assert.Equal(new Vector2(150, 0), splitter.Position);
        Assert.Equal(new Vector2(154, 0), fill.Position);
        Assert.Equal(1, moved);

        // 400 wide: the fill keeps 50, so the side stops at 400 - 4 - 50
        Drag(new(152, 50), new(1000, 50));
        Assert.Equal(346, side.Size.X);

        Drag(new(348, 50), new(-500, 50));
        Assert.Equal(40, side.Size.X);

        // a click without a move doesn't count as moving it
        Drag(new(42, 50), new(42, 50));
        Assert.Equal(3, moved);
    }

    [Fact]
    public void Splitter_DockedRight_GrowsItsTargetWhenDraggedLeft()
    {
        var side = Add(new Panel { Size = new(100, 10), Dock = DockStyle.Right });
        var splitter = Add(new Splitter { Dock = DockStyle.Right });
        Add(new Label { Text = "unrelated", Dock = DockStyle.Top });
        _window.PerformLayout();

        Assert.Equal(new Vector2(296, 0), splitter.Position);
        Drag(new(298, 50), new(268, 50));

        Assert.Equal(130, side.Size.X);
        Assert.Equal(new Vector2(266, 0), splitter.Position);
    }

    [Fact]
    public void Splitter_WithoutASiblingOnItsEdge_DoesNothing()
    {
        Add(new Panel { Size = new(100, 10), Dock = DockStyle.Top });
        var splitter = Add(new Splitter());
        _window.PerformLayout();

        Assert.Null(splitter.Target);
        Drag(new(2, 100), new(50, 100));
        Assert.Equal(new Vector2(0, 10), splitter.Position);
    }

    [Fact]
    public void ResizingTheParent_RedocksAtOnce_IncludingNestedPanels()
    {
        var side = Add(new Panel { Size = new(100, 10), Dock = DockStyle.Left });
        var header = new Panel { Size = new(10, 20), Dock = DockStyle.Top };
        side.Add(header);
        _window.PerformLayout();

        _window.Size = new(500, 400);

        Assert.Equal(new Vector2(100, 400), side.Size);
        Assert.Equal(new Vector2(100, 20), header.Size);
    }

    [Fact]
    public void DockedChildren_IgnoreAnchors_AndTheLastOneSetWins()
    {
        var control = new Panel { Position = new(10, 10), Size = new(50, 50), Anchor = Anchor.All };
        control.Dock = DockStyle.Fill;
        Assert.Equal(Anchor.Top | Anchor.Left, control.Anchor);
        Add(control);

        _window.PerformLayout();
        _window.Size = new(600, 300);
        Assert.Equal(new Vector2(600, 300), control.Size);

        // anchoring undocks and restores the bounds it had before docking
        control.Anchor = Anchor.Top | Anchor.Right;
        Assert.Equal(DockStyle.None, control.Dock);
        Assert.Equal((new Vector2(10, 10), new Vector2(50, 50)), (control.Position, control.Size));
    }

    [Fact]
    public void AutoSizedControls_DockAfterMeasuring()
    {
        var label = Add(new Label { Text = "Status", Dock = DockStyle.Bottom });

        _window.PerformLayout();

        Assert.Equal((new Vector2(0, 286), new Vector2(400, 14)), (label.Position, label.Size));
    }

    [Fact]
    public void Containers_DockInsideTheirContentArea()
    {
        var group = Add(new GroupBox { Text = "G", Size = new(200, 100) });
        var inGroup = new Panel { Dock = DockStyle.Fill };
        group.Add(inGroup);

        var tabs = Add(new TabControl { Position = new(0, 120), Size = new(200, 100) });
        var page = new TabPage { Text = "P" };
        var inPage = new Panel { Dock = DockStyle.Fill };
        page.Add(inPage);
        tabs.Add(page);

        _window.PerformLayout();

        Assert.Equal((new Vector2(1, 14), new Vector2(198, 85)), (inGroup.Position, inGroup.Size));
        Assert.Equal(page.Size, inPage.Size);
    }
}
