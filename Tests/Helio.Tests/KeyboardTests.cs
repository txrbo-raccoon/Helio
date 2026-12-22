using Helio.Controls;

namespace Helio.Tests;

public class KeyboardTests
{
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };

    private void Frame() => _window.Draw(new FakeRenderContext());

    private void Tab(bool shift = false) => _window.HandleKeyDown(Key.Tab, shift ? KeyModifiers.Shift : KeyModifiers.None);

    [Fact]
    public void Tab_FollowsTabIndexThenChildOrder_SkippingNonStops()
    {
        var first = new TextBox { TabIndex = 0 };
        var third = new Button { TabIndex = 2 };
        var panel = new Panel { TabIndex = 1 };
        var second = new CheckBox();
        panel.Add(second);
        panel.Add(new Label { Text = "not a stop" });
        panel.Add(new Button { IsVisible = false });
        panel.Add(new Button { Enabled = false });
        panel.Add(new Button { TabStop = false });
        _window.Add(third);
        _window.Add(panel);
        _window.Add(first);

        Tab();
        Assert.Same(first, _window.Focused);
        Tab();
        Assert.Same(second, _window.Focused);
        Tab();
        Assert.Same(third, _window.Focused);
        Tab();
        Assert.Same(first, _window.Focused);
        Tab(shift: true);
        Assert.Same(third, _window.Focused);
    }

    [Fact]
    public void Tab_SelectsTextBoxText_AndStartsAfterAClickedNonStop()
    {
        var label = new Label { Text = "Name" };
        var box = new TextBox { Text = "hello" };
        _window.Add(new Button());
        _window.Add(label);
        _window.Add(box);
        _window.Focus(label);

        Tab();
        Assert.Same(box, _window.Focused);
        Assert.Equal("hello", box.SelectedText);
    }

    [Fact]
    public void RadioGroup_IsOneStop_AndArrowsCheckTheNext()
    {
        var a = new RadioButton { GroupName = "g" };
        var b = new RadioButton { GroupName = "g", Checked = true };
        var c = new RadioButton { GroupName = "g" };
        var after = new Button();
        _window.Add(a);
        _window.Add(b);
        _window.Add(c);
        _window.Add(after);

        Tab();
        Assert.Same(b, _window.Focused);
        Tab();
        Assert.Same(after, _window.Focused);

        _window.Focus(b);
        _window.HandleKeyDown(Key.Down);
        Assert.True(c.Checked);
        Assert.Same(c, _window.Focused);
        _window.HandleKeyDown(Key.Down);
        Assert.True(a.Checked);
        Assert.False(c.Checked);
        _window.HandleKeyDown(Key.Up);
        Assert.True(c.Checked);
    }

    [Fact]
    public void Tab_StaysInsideTheModalPopup()
    {
        var outside = new Button();
        _window.Add(outside);
        var dialog = new Panel { Size = new(100, 60) };
        var ok = new Button();
        var cancel = new Button();
        dialog.Add(ok);
        dialog.Add(cancel);
        _window.ShowPopup(dialog, new(10, 10), modal: true);

        Tab();
        Assert.Same(ok, _window.Focused);
        Tab();
        Assert.Same(cancel, _window.Focused);
        Tab();
        Assert.Same(ok, _window.Focused);
    }

    [Fact]
    public void Tab_SkipsWindowsHostedInTheTree()
    {
        var hosted = new Window();
        hosted.Add(new TextBox());
        var own = new Button();
        _window.Add(hosted);
        _window.Add(own);

        Tab();
        Assert.Same(own, _window.Focused);
        Tab();
        Assert.Same(own, _window.Focused);
    }

    [Fact]
    public void Enter_ClicksDefaultButton_UnlessTheFocusedControlTakesIt()
    {
        int accepted = 0, other = 0, canceled = 0;
        var ok = new Button { IsDefault = true };
        ok.Click += (_, _) => accepted++;
        var otherButton = new Button();
        otherButton.Click += (_, _) => other++;
        var cancel = new Button { IsCancel = true };
        cancel.Click += (_, _) => canceled++;
        var line = new TextBox();
        var notes = new TextBox { Multiline = true };
        foreach (var control in new Control[] { ok, otherButton, cancel, line, notes })
            _window.Add(control);

        _window.Focus(line);
        _window.HandleKeyDown(Key.Enter);
        Assert.Equal(1, accepted);

        _window.Focus(notes);
        _window.HandleKeyDown(Key.Enter);
        Assert.Equal(1, accepted);
        Assert.Equal("\n", notes.Text);

        _window.Focus(otherButton);
        _window.HandleKeyDown(Key.Enter);
        _window.HandleKeyDown(Key.Space);
        Assert.Equal((1, 2), (accepted, other));

        _window.HandleKeyDown(Key.Escape);
        Assert.Equal(1, canceled);

        // Escape with a popup open only closes it
        _window.ShowPopup(new Panel { Size = new(10, 10) }, new(0, 0));
        _window.HandleKeyDown(Key.Escape);
        Assert.Equal(1, canceled);
        Assert.False(_window.HasPopups);
    }

    [Fact]
    public void SpaceTogglesFocusedCheckBox()
    {
        var check = new CheckBox();
        _window.Add(check);
        _window.Focus(check);
        _window.HandleKeyDown(Key.Space);
        Assert.True(check.Checked);
    }

    [Fact]
    public void PreviewKeyDown_CanSwallowKeys()
    {
        var box = new TextBox { Text = "abc" };
        _window.Add(box);
        _window.Focus(box);
        box.Select(3, 0);
        Key? seen = null;
        _window.PreviewKeyDown += (_, e) =>
        {
            seen = e.Key;
            e.Handled = e.Key == Key.Backspace;
        };

        _window.HandleKeyDown(Key.Backspace);
        Assert.Equal(Key.Backspace, seen);
        Assert.Equal("abc", box.Text);

        _window.HandleKeyDown(Key.F5);
        Assert.Equal(Key.F5, seen);
    }

    private (MenuBar Bar, List<string> Clicked) AddMenus()
    {
        var clicked = new List<string>();
        MenuItem Item(string text, KeyGesture? shortcut = null, bool enabled = true)
        {
            var item = new MenuItem(text) { Shortcut = shortcut, Enabled = enabled };
            item.Click += (_, _) => clicked.Add(text);
            return item;
        }

        var file = new MenuItem("&File") { Items = { Item("&New"), Item("-"), Item("&Save", KeyGesture.Parse("Ctrl+S")), Item("E&xit", KeyGesture.Parse("Alt+F4"), enabled: false) } };
        var recent = new MenuItem("&Recent") { Items = { Item("a.txt", KeyGesture.Parse("Ctrl+Shift+O")) } };
        var edit = new MenuItem("&Edit") { Items = { recent, Item("&Undo") } };
        var bar = new MenuBar { Size = new(400, 24), Items = { file, edit } };
        _window.Add(bar);
        Frame();
        return (bar, clicked);
    }

    [Fact]
    public void MenuShortcuts_ClickEnabledItems_InSubmenusToo()
    {
        var (_, clicked) = AddMenus();
        var box = new TextBox();
        _window.Add(box);
        _window.Focus(box);

        _window.HandleKeyDown(Key.S, KeyModifiers.Control);
        _window.HandleKeyDown(Key.O, KeyModifiers.Control | KeyModifiers.Shift);
        _window.HandleKeyDown(Key.F4, KeyModifiers.Alt);
        Assert.Equal(["&Save", "a.txt"], clicked);

        // not while a modal popup is open
        _window.ShowPopup(new Panel { Size = new(10, 10) }, new(0, 0), modal: true);
        _window.HandleKeyDown(Key.S, KeyModifiers.Control);
        Assert.Equal(2, clicked.Count);
    }

    [Fact]
    public void AltLetter_OpensMenu_AndArrowsEnterNavigate()
    {
        var (_, clicked) = AddMenus();

        _window.HandleKeyDown(Key.F, KeyModifiers.Alt);
        Assert.True(_window.HasPopups);
        _window.HandleKeyDown(Key.Enter);
        Assert.Equal(["&New"], clicked);
        Assert.False(_window.HasPopups);

        // Down skips the separator, Up wraps past the disabled item
        _window.HandleKeyDown(Key.F, KeyModifiers.Alt);
        _window.HandleKeyDown(Key.Down);
        _window.HandleKeyDown(Key.Enter);
        _window.HandleKeyDown(Key.F, KeyModifiers.Alt);
        _window.HandleKeyDown(Key.Up);
        _window.HandleKeyDown(Key.Enter);
        Assert.Equal(["&New", "&Save", "&Save"], clicked);
    }

    [Fact]
    public void OpenMenu_RightLeftMoveBetweenMenusAndSubmenus_AndLettersPickItems()
    {
        var (_, clicked) = AddMenus();

        // Right on a plain item moves to the next menu, whose first item is the Recent submenu
        _window.HandleKeyDown(Key.F, KeyModifiers.Alt);
        _window.HandleKeyDown(Key.Right);
        _window.HandleKeyDown(Key.Right);
        _window.HandleKeyDown(Key.Enter);
        Assert.Equal(["a.txt"], clicked);

        // Left closes the submenu and keeps Recent highlighted
        _window.HandleKeyDown(Key.E, KeyModifiers.Alt);
        _window.HandleKeyDown(Key.Right);
        _window.HandleKeyDown(Key.Left);
        _window.HandleKeyDown(Key.Down);
        _window.HandleKeyDown(Key.Enter);
        Assert.Equal(["a.txt", "&Undo"], clicked);

        _window.HandleKeyDown(Key.E, KeyModifiers.Alt);
        _window.HandleKeyDown(Key.U);
        Assert.Equal(["a.txt", "&Undo", "&Undo"], clicked);
    }

    [Fact]
    public void Menus_DrawTextWithoutAccessKeyMarks_AndShortcutText()
    {
        AddMenus();
        _window.HandleKeyDown(Key.F, KeyModifiers.Alt);
        var ctx = new FakeRenderContext();
        _window.Draw(ctx);

        var texts = ctx.Texts.Select(x => x.Text).ToList();
        Assert.Contains("File", texts);
        Assert.Contains("Save", texts);
        Assert.Contains("Ctrl+S", texts);
        Assert.DoesNotContain(texts, x => x.Contains('&'));
    }

    [Theory]
    [InlineData("Ctrl+S", Key.S, KeyModifiers.Control)]
    [InlineData("ctrl + shift + f5", Key.F5, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData("Delete", Key.Delete, KeyModifiers.None)]
    public void KeyGesture_Parses(string text, Key key, KeyModifiers modifiers)
    {
        Assert.Equal(new KeyGesture(key, modifiers), KeyGesture.Parse(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("Super+S")]
    [InlineData("Ctrl+5")]
    [InlineData("Unknown")]
    public void KeyGesture_RejectsInvalidText(string text)
    {
        Assert.False(KeyGesture.TryParse(text, out _));
    }

    [Fact]
    public void KeyGesture_RoundTrips()
    {
        Assert.Equal("Ctrl+Shift+Alt+F12", new KeyGesture(Key.F12, KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt).ToString());
    }
}
