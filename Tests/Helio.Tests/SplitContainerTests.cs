using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;

namespace Helio.Tests;

public class SplitContainerTests
{
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };

    private SplitContainer Split(Orientation orientation = Orientation.Vertical, FixedPanel fixedPanel = FixedPanel.None)
    {
        var split = new SplitContainer { Size = new(400, 300), Orientation = orientation, FixedPanel = fixedPanel, SplitterDistance = 100 };
        split.Add(new SplitterPanel());
        split.Add(new SplitterPanel());
        _window.Add(split);
        _window.PerformLayout();
        return split;
    }

    private void Drag(Vector2 from, Vector2 to)
    {
        _window.HandleMouseMove(from);
        _window.HandleMouseDown(from, MouseButton.Left);
        _window.HandleMouseMove(to);
        _window.HandleMouseUp(to, MouseButton.Left);
    }

    [Fact]
    public void Vertical_PlacesPanelsSideBySide_AndTheBarDragsWithinTheMinimums()
    {
        var split = Split();
        int moved = 0;
        split.SplitterMoved += (_, _) => moved++;

        Assert.Equal((Vector2.Zero, new Vector2(100, 300)), (split.Panel1!.Position, split.Panel1.Size));
        Assert.Equal((new Vector2(104, 0), new Vector2(296, 300)), (split.Panel2!.Position, split.Panel2.Size));
        Assert.Same(split, _window.HitTest(new(102, 50)));

        Drag(new(102, 50), new(152, 50));
        Assert.Equal(150, split.SplitterDistance);
        Assert.Equal(new Vector2(154, 0), split.Panel2.Position);
        Assert.Equal(1, moved);

        // Panel2 keeps its 25 px minimum: 400 - 4 - 25
        Drag(new(152, 50), new(1000, 50));
        Assert.Equal(371, split.SplitterDistance);

        Drag(new(373, 50), new(-50, 50));
        Assert.Equal(25, split.SplitterDistance);
    }

    [Theory]
    [InlineData(FixedPanel.Panel1, 100)]
    [InlineData(FixedPanel.Panel2, 400)]
    [InlineData(FixedPanel.None, 200)]
    public void Resizing_KeepsTheFixedPanelsSize(FixedPanel fixedPanel, float distance)
    {
        var split = Split(Orientation.Horizontal, fixedPanel);
        Assert.Equal(new Vector2(400, 100), split.Panel1!.Size);

        split.Size = new(400, 600);

        Assert.Equal(distance, split.SplitterDistance);
        Assert.Equal(new Vector2(0, distance + 4), split.Panel2!.Position);
    }

    [Fact]
    public void Layouts_CanSetTheDistanceBeforeTheSize_AndPanelsKeepTheirChildren()
    {
        var root = LayoutLoader.Load("""
            <Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Size='400,300'>
                <SplitContainer SplitterDistance='250' Size='400,300'>
                    <SplitterPanel><Button x:Name='corner' Position='10,10' Size='20,20' Anchor='Bottom,Right' /></SplitterPanel>
                    <SplitterPanel><Panel Dock='Fill' /></SplitterPanel>
                </SplitContainer>
            </Window>
            """, ControlRegistry.CreateDefault()).Root;
        var window = (Window)root.Control;
        window.TextMeasurer = new FakeRenderContext();
        window.PerformLayout();

        var split = (SplitContainer)root.Children[0].Control;
        Assert.Equal(new Vector2(250, 300), split.Panel1!.Size);
        // the panel's first size isn't a resize, so the anchored button stays where it was declared
        Assert.Equal(new Vector2(10, 10), split.Panel1.Children[0].Position);
        Assert.Equal(split.Panel2!.Size, split.Panel2.Children[0].Size);
    }

    private sealed class FakeHost : IWindowHost
    {
        public List<Window> Opened { get; } = [];
        public List<Window> Closed { get; } = [];
        public void Open(Window window) => Opened.Add(window);
        public void Close(Window window) => Closed.Add(window);
    }

    [Fact]
    public void Windows_OpenAndCloseOthersThroughTheirHost()
    {
        var other = new Window();
        Assert.Throws<InvalidOperationException>(() => _window.ShowWindow(other));
        other.Close();

        var host = new FakeHost();
        _window.Host = host;
        _window.ShowWindow(other);
        _window.Close();

        Assert.Equal([other], host.Opened);
        Assert.Equal([_window], host.Closed);
    }
}
