using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class MessageBoxTests
{
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };
    private readonly Button _behind = new() { Size = new(400, 300) };
    private int _behindClicks;

    public MessageBoxTests()
    {
        _behind.Click += (_, _) => _behindClicks++;
        _window.Add(_behind);
    }

    /// <summary>
    /// The message box shown at the center of the window
    /// </summary>
    internal static MessageBox Top(Window window)
    {
        window.PerformLayout();
        for (var control = window.HitTest(window.Size / 2); control is not null; control = control.Parent)
        {
            if (control is MessageBox box)
                return box;
        }

        throw new InvalidOperationException("No message box at the window center");
    }

    private void Click(Vector2 point)
    {
        _window.HandleMouseMove(point);
        _window.HandleMouseDown(point, MouseButton.Left);
        _window.HandleMouseUp(point, MouseButton.Left);
    }

    private static Vector2 Center(Control control) => control.AbsolutePosition + control.Size / 2;

    [Fact]
    public void IsCenteredAndSizedToItsText()
    {
        var box = MessageBox.Show(_window, "first line\nsecond", "Caption");

        Assert.Equal((_window.Size - box.Size) / 2, box.Position);
        Assert.Equal(["Caption", "first line", "second"], box.Children.OfType<Label>().Select(x => x.Text));
        Assert.True(box.Size.X >= 280);
    }

    [Fact]
    public void BlocksEverythingBelow_UntilAButtonIsPressed()
    {
        MessageBoxResult? result = null;
        var box = MessageBox.Show(_window, "Sure?", buttons: MessageBoxButtons.OKCancel, closed: r => result = r);

        Click(new(5, 5));
        _window.HandleMouseWheel(new(0, 1));
        Assert.Equal(0, _behindClicks);
        Assert.False(_behind.IsHovered);
        Assert.True(_window.HasPopups);
        Assert.Null(result);

        var cancel = box.Children.OfType<Button>().Single(x => x.Text == "Cancel");
        Click(Center(cancel));

        Assert.Equal(MessageBoxResult.Cancel, result);
        Assert.False(_window.HasPopups);

        Click(new(5, 5));
        Assert.Equal(1, _behindClicks);
    }

    [Theory]
    [InlineData(MessageBoxButtons.OK, Key.Escape, MessageBoxResult.OK)]
    [InlineData(MessageBoxButtons.YesNo, Key.Escape, MessageBoxResult.No)]
    [InlineData(MessageBoxButtons.YesNoCancel, Key.Escape, MessageBoxResult.Cancel)]
    [InlineData(MessageBoxButtons.YesNoCancel, Key.Enter, MessageBoxResult.Yes)]
    public void Keys_PickTheDefaultAnswers(MessageBoxButtons buttons, Key key, MessageBoxResult expected)
    {
        MessageBoxResult? result = null;
        MessageBox.Show(_window, "?", buttons: buttons, closed: r => result = r);

        _window.HandleKeyDown(key);

        Assert.Equal(expected, result);
        Assert.False(_window.HasPopups);
    }

    [Fact]
    public void PopupAboveAModal_ClosesOnPressInsideTheModal_LeavingTheModalOpen()
    {
        var box = MessageBox.Show(_window, "Dialog");
        var dropdown = new Panel { Size = new(20, 20) };
        _window.ShowPopup(dropdown, new(0, 0));

        Click(Center(box));

        Assert.Null(dropdown.Parent);
        Assert.Same(_window, box.Root);
    }
}
