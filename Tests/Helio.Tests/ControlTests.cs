using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class ControlTests
{
    private readonly Window _window = new() { Size = new(400, 300), Position = new(500, 500) };
    private readonly Panel _panel = new() { Position = new(50, 50), Size = new(200, 100) };
    private readonly Button _button = new() { Text = "OK", Position = new(10, 10), Size = new(80, 30) };
    private readonly TextBox _textBox = new() { Position = new(10, 60), Size = new(150, 24) };

    public ControlTests()
    {
        _window.Add(_panel);
        _panel.Add(_button);
        _panel.Add(_textBox);
    }

    private void Click(Vector2 point)
    {
        _window.HandleMouseDown(point, MouseButton.Left);
        _window.HandleMouseUp(point, MouseButton.Left);
    }

    [Fact]
    public void HitTest_UsesRelativePositions_AndIgnoresWindowScreenPosition()
    {
        Assert.Same(_button, _window.HitTest(new(65, 65)));
        Assert.Same(_window, _window.HitTest(new(5, 5)));
        Assert.Null(_window.HitTest(new(500, 500)));
    }

    [Fact]
    public void HitTest_SkipsDisabledControls()
    {
        _button.Enabled = false;
        Assert.Same(_panel, _window.HitTest(new(65, 65)));
    }

    [Fact]
    public void Button_ClicksOnlyWhenReleasedOverIt()
    {
        int clicks = 0;
        _button.Click += (_, _) => clicks++;

        _window.HandleMouseMove(new(65, 65));
        Assert.True(_button.IsHovered);

        _window.HandleMouseDown(new(65, 65), MouseButton.Left);
        Assert.True(_button.IsPressed);
        _window.HandleMouseUp(new(66, 66), MouseButton.Left);
        Assert.Equal(1, clicks);
        Assert.False(_button.IsPressed);

        _window.HandleMouseDown(new(65, 65), MouseButton.Left);
        _window.HandleMouseUp(new(300, 250), MouseButton.Left);
        Assert.Equal(1, clicks);

        _window.HandleMouseMove(new(300, 250));
        Assert.False(_button.IsHovered);
    }

    [Fact]
    public void TextBox_FocusesOnClick_AndEditsText()
    {
        Click(new(70, 115));
        Assert.True(_textBox.IsFocused);
        Assert.Same(_textBox, _window.Focused);

        _window.HandleTextInput("helo");
        _window.HandleKeyDown(Key.Left);
        _window.HandleTextInput("l");
        Assert.Equal("hello", _textBox.Text);

        _window.HandleKeyDown(Key.End);
        _window.HandleKeyDown(Key.Backspace);
        _window.HandleKeyDown(Key.Home);
        _window.HandleKeyDown(Key.Delete);
        Assert.Equal("ell", _textBox.Text);

        _textBox.Text = "";
        _window.HandleKeyDown(Key.Backspace);
        Assert.Equal("", _textBox.Text);
    }

    [Fact]
    public void RemovedFocusedControl_StopsReceivingInput()
    {
        Click(new(70, 115));
        _panel.Remove(_textBox);
        _window.HandleTextInput("x");

        Assert.Equal("", _textBox.Text);
        Assert.False(_textBox.IsFocused);
        Assert.Null(_window.Focused);
    }

    [Fact]
    public void CheckBox_AutoSizesOnLayout_AndTogglesOnClick()
    {
        var checkBox = new CheckBox { Text = "Check", Position = new(10, 200) };
        _window.Add(checkBox);

        // FakeRenderContext: box 14 + gap 6 + 5 chars * 8
        _window.TextMeasurer = new FakeRenderContext();
        _window.PerformLayout();
        Assert.Equal(new Vector2(60, 14), checkBox.Size);

        Click(new(15, 205));
        Assert.True(checkBox.Checked);
    }

    [Fact]
    public void Label_IsSizedByEveryFrame_AndNotWithoutMeasurer()
    {
        var label = new Label { Text = "Hi" };
        _panel.Add(label);

        _window.PerformLayout();
        Assert.Equal(Vector2.Zero, label.Size);

        label.Text = "Hello";
        _window.Draw(new FakeRenderContext());
        Assert.Equal(new Vector2(40, 14), label.Size);
    }

    [Fact]
    public void Remove_DestroysControlAndItsChildren()
    {
        var probe = new LifecycleProbe();
        var inner = new LifecycleProbe();
        probe.Add(inner);

        _window.Add(probe);
        _window.Remove(probe);

        Assert.Equal(1, probe.Created);
        Assert.Equal(1, probe.Destroyed);
        Assert.Equal(1, inner.Destroyed);
    }

    private sealed class LifecycleProbe : Panel
    {
        public int Created;
        public int Destroyed;

        protected override void OnCreate() => Created++;

        protected override void OnDestroy()
        {
            Destroyed++;
            base.OnDestroy();
        }
    }
}
