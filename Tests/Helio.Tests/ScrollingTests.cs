using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class ScrollingTests
{
    private readonly Window _window = new() { Size = new(400, 300) };
    private readonly ScrollPanel _scroll = new() { Position = new(0, 0), Size = new(200, 100) };
    private readonly Button _top = new() { Position = new(0, 0), Size = new(50, 20) };
    private readonly Button _bottom = new() { Position = new(0, 280), Size = new(50, 20) };

    public ScrollingTests()
    {
        _scroll.Add(_top);
        _scroll.Add(_bottom);
        _window.Add(_scroll);
    }

    private void Wheel(Vector2 at, float notchesY)
    {
        _window.HandleMouseMove(at);
        _window.HandleMouseWheel(new Vector2(0, notchesY));
    }

    [Fact]
    public void Wheel_ScrollsChildren_AndClampsToContent()
    {
        Assert.Equal(new Vector2(50, 300), _scroll.ContentSize);

        Wheel(new(20, 50), -1);
        Assert.Equal(new Vector2(0, 40), _scroll.ScrollOffset);
        Assert.Equal(new Vector2(0, -40), _top.AbsolutePosition);

        Wheel(new(20, 50), -100);
        Assert.Equal(new Vector2(0, 200), _scroll.ScrollOffset);
        Assert.Equal(new Vector2(0, 80), _bottom.AbsolutePosition);

        Wheel(new(20, 50), 100);
        Assert.Equal(Vector2.Zero, _scroll.ScrollOffset);
    }

    [Fact]
    public void ScrolledOutChildren_AreNotHittable()
    {
        Assert.Null(_scroll.HitTest(new(20, 290)));

        Wheel(new(20, 50), -100);
        Assert.Same(_bottom, _window.HitTest(new(20, 90)));
        Assert.Same(_scroll, _window.HitTest(new(20, 5)));
    }

    [Fact]
    public void Wheel_BubblesToParent_WhenChildCantScroll()
    {
        var outer = new ScrollPanel { Position = new(210, 0), Size = new(100, 100) };
        var inner = new ScrollPanel { Position = new(0, 0), Size = new(100, 50) };
        inner.Add(new Button { Size = new(10, 20) });
        outer.Add(inner);
        outer.Add(new Button { Position = new(0, 400), Size = new(10, 10) });
        _window.Add(outer);

        Wheel(new(250, 10), -1);

        Assert.Equal(Vector2.Zero, inner.ScrollOffset);
        Assert.Equal(new Vector2(0, 40), outer.ScrollOffset);
    }

    [Fact]
    public void ScrollbarDrag_MovesOffset()
    {
        // vertical bar is the right 10px; dragging to the bottom reaches the end
        _window.HandleMouseDown(new(195, 5), MouseButton.Left);
        _window.HandleMouseMove(new(195, 99));
        _window.HandleMouseUp(new(195, 99), MouseButton.Left);

        Assert.Equal(new Vector2(0, 200), _scroll.ScrollOffset);
    }

    [Fact]
    public void VerticalBar_CanForceTheHorizontalOne_AndBothReserveSpace()
    {
        // 195 wide fits in 200, but not in the 190 left by the vertical bar
        var wide = new Button { Position = new(0, 0), Size = new(195, 20) };
        _scroll.Add(wide);

        Wheel(new(20, 50), -100);
        _window.HandleMouseWheel(new(100, 0));

        // client is 190x90: max offset is content minus client, not minus the full size
        Assert.Equal(new Vector2(5, 210), _scroll.ScrollOffset);
        // the last child's bottom edge lands on the client's bottom edge, right above the horizontal bar
        Assert.Equal(new Vector2(-5, 70), _bottom.AbsolutePosition);
    }

    [Fact]
    public void ContentUnderABar_IsNotHittable()
    {
        var underBar = new Button { Position = new(150, 0), Size = new(50, 20) };
        _scroll.Add(underBar);

        Assert.Same(underBar, _window.HitTest(new(160, 5)));
        Assert.Same(_scroll, _window.HitTest(new(195, 5)));
    }

    [Fact]
    public void Draw_BalancesClips()
    {
        var ctx = new FakeRenderContext();
        _window.Add(new ListBox { Size = new(50, 50) });
        _window.Add(new TextBox { Size = new(50, 20) });

        _window.Draw(ctx);

        Assert.Equal(0, ctx.ClipDepth);
    }

    [Fact]
    public void TextBox_ScrollsToKeepCaretVisible()
    {
        var textBox = new TextBox { Position = new(0, 200), Size = new(48, 20) };
        _window.Add(textBox);
        _window.Focus(textBox);
        _window.HandleTextInput("abcdefghij"); // 80px in a 40px inner box

        var ctx = new FakeRenderContext();
        textBox.Draw(ctx);
        var drawn = Assert.Single(ctx.Texts);

        // caret at 80 must sit at the inner right edge (padding 4 + inner 39)
        Assert.Equal(4 + 39 - 80, drawn.Position.X);

        _window.HandleKeyDown(Key.Home);
        ctx = new FakeRenderContext();
        textBox.Draw(ctx);
        Assert.Equal(4, Assert.Single(ctx.Texts).Position.X);
    }
}
