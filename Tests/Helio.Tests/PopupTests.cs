using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class PopupTests
{
    private readonly FakeRenderContext _ctx = new();
    private readonly Window _window;

    public PopupTests() => _window = new() { Size = new(400, 300), TextMeasurer = _ctx };

    private void Click(float x, float y)
    {
        _window.HandleMouseMove(new(x, y));
        _window.HandleMouseDown(new(x, y), MouseButton.Left);
        _window.HandleMouseUp(new(x, y), MouseButton.Left);
    }

    // only needed to inspect drawn text: popups are laid out when they open
    private void Frame() => _window.Draw(_ctx);

    [Fact]
    public void Popup_IsHitBeforeTheTree_AndOutsideClickClosesAndIsSwallowed()
    {
        int clicks = 0;
        var button = new Button { Size = new(100, 100) };
        button.Click += (_, _) => clicks++;
        _window.Add(button);

        bool closed = false;
        var popup = new Panel { Size = new(50, 50) };
        _window.ShowPopup(popup, new(10, 10), closed: () => closed = true);

        Assert.Same(popup, _window.HitTest(new(20, 20)));

        Click(80, 80);
        Assert.True(closed);
        Assert.False(_window.HasPopups);
        Assert.Equal(0, clicks);

        Click(80, 80);
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void ClosingAPopup_ClosesThoseOpenedAfterIt()
    {
        var first = new Panel { Size = new(10, 10) };
        var second = new Panel { Size = new(10, 10) };
        var third = new Panel { Size = new(10, 10) };
        _window.ShowPopup(first, new(0, 0));
        _window.ShowPopup(second, new(20, 0));
        _window.ShowPopup(third, new(40, 0));

        _window.ClosePopup(second);

        Assert.Same(_window, first.Root);
        Assert.Null(second.Parent);
        Assert.Null(third.Parent);
    }

    [Fact]
    public void Escape_ClosesTopmostPopupOnly()
    {
        var first = new Panel { Size = new(10, 10) };
        var second = new Panel { Size = new(10, 10) };
        _window.ShowPopup(first, new(0, 0));
        _window.ShowPopup(second, new(20, 0));

        _window.HandleKeyDown(Key.Escape);

        Assert.NotNull(first.Parent);
        Assert.Null(second.Parent);
    }

    [Fact]
    public void Popup_IsKeptInsideTheWindow()
    {
        var popup = new Panel { Size = new(100, 100) };
        _window.ShowPopup(popup, new(390, 290));

        Assert.Equal(new Vector2(300, 200), popup.Position);
    }

    [Fact]
    public void ComboBox_OpensPicksAndCloses()
    {
        var combo = new ComboBox { Position = new(10, 10), Size = new(120, 24) };
        combo.Items.AddRange(["Top", "Bottom", "Left", "Right"]);
        _window.Add(combo);

        Click(50, 20);
        Assert.True(combo.IsDroppedDown);

        // rows of 22 start right below the combo at y = 34: "Left" is row 2
        Click(50, 34 + 2 * 22 + 5);

        Assert.False(combo.IsDroppedDown);
        Assert.Equal("Left", combo.SelectedItem);
        Assert.True(combo.IsFocused);
    }

    [Fact]
    public void ComboBox_PressingItAgainCloses_WithoutReopening()
    {
        var combo = new ComboBox { Size = new(120, 24) };
        combo.Items.Add("a");
        _window.Add(combo);

        Click(50, 10);
        Click(50, 10);

        Assert.False(combo.IsDroppedDown);
    }

    [Fact]
    public void ComboBox_KeyboardPicksInDropDown()
    {
        var combo = new ComboBox { Size = new(120, 24) };
        combo.Items.AddRange(["a", "b", "c"]);
        combo.SelectedIndex = 0;
        _window.Add(combo);
        _window.Focus(combo);

        _window.HandleKeyDown(Key.Down);
        Assert.Equal(1, combo.SelectedIndex);

        _window.HandleKeyDown(Key.Enter);
        Assert.True(combo.IsDroppedDown);
        _window.HandleKeyDown(Key.Down);
        Assert.Equal(1, combo.SelectedIndex); // dropdown moves its own highlight until Enter
        _window.HandleKeyDown(Key.Enter);

        Assert.False(combo.IsDroppedDown);
        Assert.Equal(2, combo.SelectedIndex);
    }

    private (MenuBar Bar, MenuItem Save, MenuItem Recent) BuildMenu()
    {
        var file = new MenuItem("File");
        var save = new MenuItem("Save");
        var recent = new MenuItem("Recent");
        recent.Items.Add(new MenuItem("a.helio.xml"));
        file.Items.AddRange([new MenuItem("Open"), new MenuItem("-"), save, recent, new MenuItem("Disabled") { Enabled = false }]);

        var edit = new MenuItem("Edit");
        edit.Items.Add(new MenuItem("Undo"));

        var bar = new MenuBar { Size = new(400, 24) };
        bar.Items.AddRange([file, edit]);
        _window.Add(bar);
        _window.PerformLayout();
        return (bar, save, recent);
    }

    // FakeRenderContext: 8px per char + 2 * 10 padding → "File" spans 0..52, "Edit" 52..104
    // popup rows: Open 1..25, separator 25..34, Save 34..58, Recent 58..82, Disabled 82..106, starting at y = 24
    [Fact]
    public void MenuBar_ClickLeafRaisesClickAndClosesEverything()
    {
        var (_, save, _) = BuildMenu();
        int saves = 0;
        save.Click += (_, _) => saves++;

        Click(20, 10);
        Assert.True(_window.HasPopups);

        Click(40, 24 + 40);

        Assert.Equal(1, saves);
        Assert.False(_window.HasPopups);
    }

    [Fact]
    public void MenuBar_HoverSwitchesOpenMenu_AndClickingOpenItemCloses()
    {
        BuildMenu();
        Click(20, 10);

        _window.HandleMouseMove(new(70, 10));
        Assert.True(_window.HasPopups);
        Frame();
        // the open popup is now Edit's: its first row is "Undo", 1 popup only
        Assert.Contains(_ctx.Texts, t => t.Text == "Undo");

        Click(70, 10);
        Assert.False(_window.HasPopups);
    }

    [Fact]
    public void Menu_HoverOpensSubmenu_SeparatorsAndDisabledItemsDoNothing()
    {
        var (_, _, recent) = BuildMenu();
        int recentClicks = 0;
        recent.Click += (_, _) => recentClicks++;

        Click(20, 10);

        _window.HandleMouseMove(new(40, 24 + 70));
        Frame();
        Assert.Contains(_ctx.Texts, t => t.Text == "a.helio.xml");

        Click(40, 24 + 70); // item with submenu: no Click event
        Click(40, 24 + 29); // separator
        Click(40, 24 + 95); // disabled
        Assert.Equal(0, recentClicks);
        Assert.True(_window.HasPopups);
    }

    [Fact]
    public void ContextMenu_ShowsAtPosition()
    {
        int clicks = 0;
        var delete = new MenuItem("Delete");
        delete.Click += (_, _) => clicks++;

        _window.ShowContextMenu([delete], new(100, 100));
        Click(110, 110);

        Assert.Equal(1, clicks);
        Assert.False(_window.HasPopups);
    }

    [Fact]
    public void WheelOutsidePopups_ClosesThem()
    {
        _window.ShowPopup(new Panel { Size = new(10, 10) }, new(0, 0));
        _window.HandleMouseMove(new(200, 200));

        _window.HandleMouseWheel(new(0, 1));

        Assert.False(_window.HasPopups);
    }
}
