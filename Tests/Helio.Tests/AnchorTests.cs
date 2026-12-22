using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class AnchorTests
{
    private readonly Window _window = new() { Size = new(400, 300) };
    private readonly Button _topLeft = new() { Position = new(10, 10), Size = new(50, 20) };
    private readonly Panel _stretch = new() { Position = new(10, 50), Size = new(380, 200), Anchor = Anchor.All };
    private readonly Button _bottomRight = new() { Position = new(330, 270), Size = new(60, 20), Anchor = Anchor.Bottom | Anchor.Right };
    private readonly Button _centered = new() { Position = new(175, 140), Size = new(50, 20), Anchor = Anchor.None };
    private readonly Button _inner = new() { Position = new(5, 5), Size = new(370, 20), Anchor = Anchor.Top | Anchor.Left | Anchor.Right };

    public AnchorTests()
    {
        _stretch.Add(_inner);
        _window.Add(_topLeft);
        _window.Add(_stretch);
        _window.Add(_bottomRight);
        _window.Add(_centered);
    }

    [Fact]
    public void Grow_AppliesEveryAnchorRule()
    {
        _window.Size = new(600, 400);

        Assert.Equal(new Vector2(10, 10), _topLeft.Position);
        Assert.Equal(new Vector2(50, 20), _topLeft.Size);
        Assert.Equal(new Vector2(10, 50), _stretch.Position);
        Assert.Equal(new Vector2(580, 300), _stretch.Size);
        Assert.Equal(new Vector2(530, 370), _bottomRight.Position);
        Assert.Equal(new Vector2(60, 20), _bottomRight.Size);
        Assert.Equal(new Vector2(275, 190), _centered.Position);
        Assert.Equal(new Vector2(570, 20), _inner.Size);
    }

    [Fact]
    public void ShrinkPastZero_ThenGrowBack_RestoresOriginalLayout()
    {
        _window.Size = new(10, 10);
        Assert.Equal(Vector2.Zero, _stretch.Size);

        _window.Size = new(400, 300);
        Assert.Equal(new Vector2(380, 200), _stretch.Size);
        Assert.Equal(new Vector2(370, 20), _inner.Size);
        Assert.Equal(new Vector2(330, 270), _bottomRight.Position);
        Assert.Equal(new Vector2(175, 140), _centered.Position);
    }

    [Fact]
    public void ChildAddedAfterResize_AnchorsFromWhereItWasPlaced()
    {
        _window.Size = new(500, 300);
        var late = new Button { Size = new(100, 10), Anchor = Anchor.Left | Anchor.Right };
        _window.Add(late);

        _window.Size = new(700, 300);
        Assert.Equal(new Vector2(300, 10), late.Size);
    }
}
