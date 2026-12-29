using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class TouchTests
{
    private readonly Window _window = new() { Size = new(400, 600), TextMeasurer = new FakeRenderContext() };

    private ListBox AddList()
    {
        var list = new ListBox { Position = new(0, 300), Size = new(150, 66) }; // 3 rows of 22
        list.Items.AddRange(Enumerable.Range(0, 50).Select(i => $"Item {i}"));
        _window.Add(list);
        _window.Draw(new FakeRenderContext());
        return list;
    }

    private static string FirstDrawnItem(Window window)
    {
        var ctx = new FakeRenderContext();
        window.Draw(ctx);
        return ctx.Texts.First(x => x.Text.StartsWith("Item")).Text;
    }

    [Fact]
    public void Tap_ClicksOnRelease_AndDragScrollsWithoutSelecting()
    {
        var list = AddList();
        _window.HandleTouchDown(new(50, 311));
        Assert.Equal(-1, list.SelectedIndex);
        _window.HandleTouchUp(new(52, 312));
        Assert.Equal(0, list.SelectedIndex);

        // dragging up shows later rows
        _window.HandleTouchDown(new(50, 360));
        _window.HandleTouchMove(new(50, 340));
        _window.HandleTouchMove(new(50, 316));
        _window.HandleTouchUp(new(50, 316));
        Assert.Equal(0, list.SelectedIndex);
        Assert.Equal("Item 2", FirstDrawnItem(_window));
    }

    [Fact]
    public void LiftingTheFinger_LeavesNothingHovered()
    {
        var list = AddList();
        var button = new Button { Size = new(100, 30) };
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        _window.Add(button);

        _window.HandleTouchDown(new(50, 15));
        Assert.True(button.IsHovered);
        _window.HandleTouchUp(new(50, 15));
        Assert.False(button.IsHovered);
        Assert.Equal(1, clicks);

        _window.HandleTouchDown(new(50, 311));
        _window.HandleTouchUp(new(50, 311));
        Assert.False(list.IsHovered);
        Assert.Equal(0, list.SelectedIndex);
    }

    [Fact]
    public void Fling_KeepsScrollingAfterRelease_AndStops()
    {
        AddList();
        _window.HandleTouchDown(new(50, 360));
        for (int i = 1; i <= 5; i++)
        {
            _window.HandleTouchMove(new(50, 360 - i * 10));
            _window.Update(0.016f);
        }

        _window.HandleTouchUp(new(50, 310));
        Assert.True(_window.IsAnimating);
        var before = FirstDrawnItem(_window);

        for (int i = 0; i < 300 && _window.IsAnimating; i++)
            _window.Update(0.016f);

        Assert.False(_window.IsAnimating);
        Assert.NotEqual(before, FirstDrawnItem(_window));

        // a new touch stops a fling at once
        _window.HandleTouchDown(new(50, 360));
        _window.HandleTouchMove(new(50, 300));
        _window.Update(0.016f);
        _window.HandleTouchUp(new(50, 300));
        _window.HandleTouchDown(new(50, 320));
        Assert.False(_window.IsAnimating);
    }

    [Fact]
    public void OutsideScrollables_TheFingerDragsLikeTheMouse()
    {
        var slider = new Slider { Size = new(200, 24), Value = 0 };
        _window.Add(slider);
        _window.HandleTouchDown(new(2, 12));
        _window.HandleTouchMove(new(100, 12));
        Assert.True(slider.Value > 30);
        _window.HandleTouchUp(new(100, 12));
    }

    [Fact]
    public void TouchMode_ShowsTheKeyboardForTextBoxes_AndTypesWithoutTakingFocus()
    {
        var name = new TextBox { Position = new(10, 10), Size = new(200, 26) };
        var amount = new NumericUpDown { Position = new(10, 500), Size = new(100, 26), Maximum = 1000, Culture = "es-ES", DecimalPlaces = 2 };
        var ok = new Button { Position = new(300, 10), Size = new(80, 30), IsDefault = true };
        int clicks = 0;
        ok.Click += (_, _) => clicks++;
        _window.Add(name);
        _window.Add(amount);
        _window.Add(ok);
        _window.TouchMode = true;

        _window.Focus(name);
        var keyboard = Assert.IsType<OnScreenKeyboard>(_window.OnScreenKeyboard);
        Assert.Equal(KeyboardKind.Text, keyboard.Layout);
        Assert.Equal(new Vector2(0, 40), keyboard.Position); // below the box, as wide as the window

        // number pad above a box near the bottom: 260 x 212
        _window.Focus(amount);
        keyboard = _window.OnScreenKeyboard!;
        Assert.Equal(KeyboardKind.Number, keyboard.Layout);
        Assert.Equal(new Vector2(10, 500 - 212 - 4), keyboard.Position);

        // keys 64 apart from x 4: "7", then the decimal key (row 3, second), "5"
        var origin = keyboard.Position;
        amount.SelectAll();
        Tap(origin + new Vector2(34, 28));
        Tap(origin + new Vector2(98, 4 + 3 * 52 + 24));
        Tap(origin + new Vector2(98, 4 + 52 + 24));
        Assert.Equal("7,5", amount.Text);
        Assert.Same(amount, _window.Focused);

        // Enter reaches the default button even with the keyboard open
        Tap(origin + new Vector2(194, 4 + 3 * 52 + 24));
        Assert.Equal(1, clicks);
        Assert.Equal(7.5m, amount.Value);

        // a press outside the keyboard isn't swallowed
        Tap(new(20, 20));
        Assert.Same(name, _window.Focused);
        Assert.Equal(KeyboardKind.Text, _window.OnScreenKeyboard!.Layout);

        _window.Focus(ok);
        Assert.Null(_window.OnScreenKeyboard);
    }

    [Fact]
    public void HideKey_DismissesUntilTheBoxIsTappedAgain()
    {
        var amount = new NumericUpDown { Position = new(10, 10), Size = new(100, 26) };
        _window.Add(amount);
        _window.TouchMode = true;
        _window.Focus(amount);
        var origin = _window.OnScreenKeyboard!.Position;

        // the hide key is the last of row 2 on the number pad
        Tap(origin + new Vector2(226, 4 + 2 * 52 + 24));
        Assert.Null(_window.OnScreenKeyboard);
        Assert.Same(amount, _window.Focused);

        Tap(new(20, 20));
        Assert.NotNull(_window.OnScreenKeyboard);

        _window.TouchMode = false;
        Assert.Null(_window.OnScreenKeyboard);
    }

    [Fact]
    public void AKeypadInTheLayout_TypesIntoTheFocusedBox_AndReplacesThePopup()
    {
        var box = new TextBox { Size = new(200, 26) };
        var pad = new OnScreenKeyboard { Layout = KeyboardKind.Number, Position = new(0, 100), Size = new(260, 212) };
        _window.Add(box);
        _window.Add(pad);
        _window.TouchMode = true;
        _window.Focus(box);
        Assert.Null(_window.OnScreenKeyboard);

        Tap(new(34, 128));
        Tap(new(226, 128)); // backspace
        Tap(new(98, 128));
        Assert.Equal("8", box.Text);
        Assert.Same(box, _window.Focused);
    }

    [Fact]
    public void TouchMode_AppliesCoarsePointerStyles()
    {
        var list = AddList();
        Assert.Equal(22, list.RowHeight);

        _window.TouchMode = true;
        _window.Draw(new FakeRenderContext());
        Assert.Equal(40, list.RowHeight);
        Assert.Equal(18, list.FontSize);
    }

    [Fact]
    public void Scale_DefaultsToTheSystemScale_UntilSet()
    {
        Assert.Equal(1, _window.Scale);
        _window.Scale = 1.5f;
        Assert.Equal(1.5f, _window.Scale);
    }

    private void Tap(Vector2 point)
    {
        _window.HandleTouchDown(point);
        _window.HandleTouchUp(point);
    }
}
