using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;

namespace Helio.Tests;

[Collection("Assets")]
public class NewControlTests
{
    private readonly FakeRenderContext _ctx = new();
    private readonly Window _window;

    public NewControlTests() => _window = new Window { Size = new(400, 300), TextMeasurer = _ctx };

    private void Click(Vector2 point)
    {
        _window.HandleMouseMove(point);
        _window.HandleMouseDown(point, MouseButton.Left);
        _window.HandleMouseUp(point, MouseButton.Left);
    }

    [Fact]
    public void RadioButtons_AreExclusivePerParentAndGroup()
    {
        var a = new RadioButton { Text = "A", Position = new(0, 0) };
        var b = new RadioButton { Text = "B", Position = new(0, 30) };
        var other = new RadioButton { Text = "C", GroupName = "other", Position = new(0, 60), Checked = true };
        _window.Add(a);
        _window.Add(b);
        _window.Add(other);
        _window.PerformLayout();

        Click(new(5, 5));
        Assert.True(a.Checked);

        Click(new(5, 35));
        Assert.False(a.Checked);
        Assert.True(b.Checked);
        Assert.True(other.Checked);

        // clicking a checked radio keeps it checked
        Click(new(5, 35));
        Assert.True(b.Checked);
    }

    [Fact]
    public void Slider_FollowsTheMouseAndKeys_WithinItsRange()
    {
        // track runs from x = 8 to 208 (thumb radius 8)
        var slider = new Slider { Size = new(216, 24), Maximum = 200, Value = 500 };
        int changes = 0;
        slider.ValueChanged += (_, _) => changes++;
        _window.Add(slider);

        Assert.Equal(200, slider.Value);

        _window.HandleMouseMove(new(58, 12));
        _window.HandleMouseDown(new(58, 12), MouseButton.Left);
        Assert.Equal(50, slider.Value);

        _window.HandleMouseMove(new(1000, 12));
        Assert.Equal(200, slider.Value);
        _window.HandleMouseUp(new(1000, 12), MouseButton.Left);

        _window.HandleKeyDown(Key.Home);
        Assert.Equal(0, slider.Value);
        _window.HandleKeyDown(Key.Right);
        Assert.Equal(1, slider.Value);
        Assert.Equal(4, changes);
    }

    [Fact]
    public void ValueRanges_CanBeSetInAnyOrder()
    {
        var registry = ControlRegistry.CreateDefault();
        var root = LayoutLoader.Load("""
            <Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'>
                <ProgressBar Value='150' Maximum='200' />
                <NumericUpDown Value='-5' Minimum='-10' DecimalPlaces='2' Culture='en-US' />
            </Window>
            """, registry).Root;

        Assert.Equal(150, ((ProgressBar)root.Children[0].Control).Value);
        var number = (NumericUpDown)root.Children[1].Control;
        Assert.Equal(-5, number.Value);
        Assert.Equal("-5.00", number.Text);
    }

    [Fact]
    public void NumericUpDown_TypesStepsAndClamps()
    {
        var number = new NumericUpDown { Size = new(100, 26), Maximum = 50 };
        _window.Add(number);
        _window.Focus(number);

        // focusing selects the text, so typing replaces it
        _window.HandleTextInput("4");
        _window.HandleTextInput("2");
        Assert.Equal("42", number.Text);
        Assert.Equal(42, number.Value);

        _window.HandleKeyDown(Key.Up);
        Assert.Equal("43", number.Text);

        _window.HandleKeyDown(Key.End);
        _window.HandleKeyDown(Key.Backspace);
        _window.HandleTextInput("9");
        Assert.Equal(49, number.Value);

        // arrow buttons: right 18 px, upper half steps up
        Click(new(95, 5));
        Click(new(95, 5));
        Assert.Equal(50, number.Value);
        Click(new(95, 20));
        Assert.Equal(49, number.Value);

        _window.Focus(null);
        _window.PerformLayout();
        Assert.Equal("49", number.Text);
    }

    [Fact]
    public void TabControl_ShowsOnlyTheSelectedPage_AndSwitchesOnHeaderClick()
    {
        var tabs = new TabControl { Size = new(300, 200) };
        var first = new TabPage { Text = "One" };
        var second = new TabPage { Text = "Two" };
        var button = new Button { Position = new(10, 10), Size = new(50, 20) };
        second.Add(button);
        tabs.Add(first);
        tabs.Add(second);
        _window.Add(tabs);
        _window.PerformLayout();

        Assert.True(first.IsVisible);
        Assert.False(second.IsVisible);
        Assert.Equal(new Vector2(1, TabControl.HeaderHeight), second.Position);
        Assert.Equal(new Vector2(298, 171), second.Size);

        // "One" is 3 chars * 8 + 2 * 12 = 48 wide, so "Two" starts at x = 48
        Click(new(60, 10));
        _window.PerformLayout();

        Assert.Equal(1, tabs.SelectedIndex);
        Assert.True(second.IsVisible);
        Assert.Same(button, _window.HitTest(new(15, TabControl.HeaderHeight + 15)));
    }

    [Fact]
    public void Tabs_ThatDontFit_ScrollWithArrowsAndWheel_AndKeepTheSelectedOneInView()
    {
        // four tabs of 4 * 8 + 24 = 56 in 150: 102 for tabs, then two 24 px arrows
        var tabs = new TabControl { Size = new(150, 100) };
        for (int i = 0; i < 4; i++)
            tabs.Add(new TabPage { Text = $"Tab{i}" });
        _window.Add(tabs);
        _window.PerformLayout();

        Assert.Equal(0, tabs.TabAt(new(10, 10)));
        Assert.Equal(-1, tabs.TabAt(new(110, 10)));

        // the right arrow scrolls without selecting: 0.8 * 102 = 81.6
        Click(new(140, 10));
        _window.PerformLayout();
        Assert.Equal(0, tabs.SelectedIndex);
        Assert.Equal(1, tabs.TabAt(new(10, 10)));

        _window.HandleMouseMove(new(10, 10));
        _window.HandleMouseWheel(new(0, 10));
        _window.PerformLayout();
        Assert.Equal(0, tabs.TabAt(new(10, 10)));

        tabs.SelectedIndex = 3;
        _window.PerformLayout();
        Assert.Equal(3, tabs.TabAt(new(100, 10)));
    }

    [Fact]
    public void BottomTabs_ShareTheWidth_UnderThePage()
    {
        var tabs = new TabControl { Size = new(300, 200), TabPlacement = TabPlacement.Bottom };
        tabs.Add(new TabPage { Text = "One" });
        tabs.Add(new TabPage { Text = "Two" });
        _window.Add(tabs);
        _window.PerformLayout();

        Assert.Equal(new Vector2(300, 144), tabs.SelectedPage!.Size);
        Click(new(160, 10));
        Assert.Equal(0, tabs.SelectedIndex);
        Click(new(160, 190));
        Assert.Equal(1, tabs.SelectedIndex);
    }

    [Fact]
    public void Toast_ShowsAndGoesAwayByItself()
    {
        _window.ShowToast("Saved", seconds: 2);
        _window.Draw(_ctx);
        Assert.Contains(_ctx.Texts, x => x.Text == "Saved");

        _window.Update(1);
        Assert.True(HasToast());
        _window.Update(1.5f);
        Assert.False(HasToast());

        bool HasToast()
        {
            _ctx.Texts.Clear();
            _window.Draw(_ctx);
            return _ctx.Texts.Any(x => x.Text == "Saved");
        }
    }

    [Fact]
    public void TabPage_KeepsItsChildrenWhereDeclared_OnItsFirstSize()
    {
        var page = new TabPage();
        var corner = new Button { Position = new(10, 10), Size = new(20, 20), Anchor = Anchor.Bottom | Anchor.Right };
        page.Add(corner);
        var tabs = new TabControl { Size = new(300, 200) };
        tabs.Add(page);
        _window.Add(tabs);

        _window.PerformLayout();
        Assert.Equal(new Vector2(10, 10), corner.Position);

        tabs.Size = new(320, 200);
        _window.PerformLayout();
        Assert.Equal(new Vector2(30, 10), corner.Position);
    }

    [Fact]
    public void ImageView_StretchesUniformly_OrShowsAPlaceholder()
    {
        Assets.BaseDirectory = Path.GetTempPath();
        var image = new ImageView { Source = "logo.png", Size = new(100, 100) };
        _window.Add(image);
        _ctx.KnownImages["logo.png"] = new(50, 25);

        _window.Draw(_ctx);

        var (path, position, size) = Assert.Single(_ctx.Images);
        Assert.Equal(Path.Combine(Path.GetTempPath(), "logo.png"), path);
        Assert.Equal(new Vector2(100, 50), size);
        Assert.Equal(new Vector2(0, 25), position);

        image.Source = "missing.png";
        _window.Draw(_ctx);
        Assert.Single(_ctx.Images);
        Assert.Contains(_ctx.Texts, t => t.Text == "missing.png");
    }
}
