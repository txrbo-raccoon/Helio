using System.Drawing;
using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Controls.Styling;
using Helio.Tests.Layouts;

namespace Helio.Tests;

public class StylingTests
{
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };
    private readonly Button _button = new() { Position = new(10, 10), Size = new(100, 30) };
    private readonly Label _label = new() { Text = "Hi", Position = new(10, 50) };
    private readonly Panel _panel = new() { Position = new(200, 0), Size = new(200, 300) };
    private readonly Label _inner = new() { Text = "In" };

    public StylingTests()
    {
        _window.Add(_button);
        _window.Add(_label);
        _window.Add(_panel);
        _panel.Add(_inner);
    }

    private void Css(string css)
    {
        _window.Stylesheets.Add(Stylesheet.Parse(css));
        _window.PerformLayout();
    }

    private static string TestsDirectory([System.Runtime.CompilerServices.CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static Color Hex(int rgb) => Color.FromArgb(unchecked((int)0xFF000000) | rgb);

    [Fact]
    public void DefaultTheme_StylesEveryControl_InLightAndDark()
    {
        _window.PerformLayout();
        Assert.Equal(Hex(0xFFFFFF), _window.BackgroundColor);
        Assert.Equal(Hex(0xE1E1E1), _button.BackgroundColor);
        Assert.Equal(Hex(0x000000), _label.TextColor);

        _window.ThemeMode = ThemeMode.Dark;
        _window.PerformLayout();
        Assert.True(_window.IsDarkMode);
        Assert.Equal(Hex(0x202020), _window.BackgroundColor);
        Assert.Equal(Hex(0xF0F0F0), _label.TextColor);
    }

    [Fact]
    public void ValuesSetInCodeOrXml_BeatStylesheets()
    {
        _button.BackgroundColor = Color.Red;
        Css("Button { background-color: Blue; }");

        Assert.Equal(Color.Red, _button.BackgroundColor);
        Assert.Equal(Hex(0x000000), _button.TextColor);
    }

    [Fact]
    public void PseudoClasses_FollowTheControlState()
    {
        _window.HandleMouseMove(new(20, 20));
        _window.PerformLayout();
        Assert.Equal(Hex(0xE5F1FB), _button.BackgroundColor);

        _label.Enabled = false;
        _window.PerformLayout();
        Assert.Equal(Hex(0x808080), _label.TextColor);
    }

    [Fact]
    public void IdBeatsClassBeatsType_AndLaterSheetsWinTies()
    {
        _button.Id = "ok";
        _button.StyleClass = "primary big";
        Css("Button { background-color: Red; } .primary { background-color: Green; }");
        Assert.Equal(Color.Green, _button.BackgroundColor);

        Css("#ok { background-color: Blue; }");
        Assert.Equal(Color.Blue, _button.BackgroundColor);

        Css(".primary.big { color: Yellow; } Button.primary.big { color: Orange; } .big.primary { color: Purple; }");
        Assert.Equal(Color.Orange, _button.TextColor);

        Css("Button { border-color: Red; } Button { border-color: Lime; }");
        Assert.Equal(Color.Lime, _button.BorderColor);
    }

    [Fact]
    public void DescendantSelectors_MatchAncestorsInOrder()
    {
        _panel.Id = "side";
        Css("#side Label { color: Red; } Window #side Label { font-size: 20; } #side Window Label { color: Blue; }");

        Assert.Equal(Color.Red, _inner.TextColor);
        Assert.Equal(20, _inner.FontSize);
        Assert.Equal(Hex(0x000000), _label.TextColor);

        // Window is a Panel, so a Panel ancestor matches every control in the window
        Css("Panel Label { color: Green; }");
        Assert.Equal(Color.Green, _label.TextColor);
    }

    [Fact]
    public void TypeSelectors_MatchSubclasses()
    {
        var list = new ListBox();
        _window.Add(list);
        Css("ListControl { row-height: 40; selection-color: Red; }");

        Assert.Equal(Color.Red, list.SelectionColor);
    }

    [Fact]
    public void Variables_CanBeOverridden_AndFallBack()
    {
        var textBox = new TextBox();
        _window.Add(textBox);
        _window.Focus(textBox);

        Css(":root { --accent: #FF0000; } Label { color: var(--missing, #00FF00); } Button { color: var(--missing); }");

        Assert.Equal(Hex(0xFF0000), textBox.BorderColor);
        Assert.Equal(Hex(0x00FF00), _label.TextColor);
        // an unresolved variable drops the declaration, so the theme's value stays
        Assert.Equal(Hex(0x000000), _button.TextColor);
    }

    [Fact]
    public void MediaRules_ApplyOnlyToTheirScheme()
    {
        Css("@media (prefers-color-scheme: dark) { Label { color: Red; } } @media (prefers-color-scheme: light) { Label { color: Blue; } }");
        Assert.Equal(Color.Blue, _label.TextColor);

        _window.ThemeMode = ThemeMode.Dark;
        _window.PerformLayout();
        Assert.Equal(Color.Red, _label.TextColor);
    }

    [Fact]
    public void FontSize_FromStylesheets_ReachesLayout()
    {
        Css("Label { font-size: 22; }");
        Assert.Equal(new Vector2(16, 22), _label.Size);
    }

    [Fact]
    public void ComboBox_LooksFocusedWhileItsDropDownIsOpen()
    {
        var combo = new ComboBox { Size = new(100, 24), Position = new(10, 100) };
        combo.Items.Add("a");
        _window.Add(combo);

        combo.Open();
        _window.PerformLayout();

        Assert.False(combo.IsFocused);
        Assert.Equal(Hex(0x0078D7), combo.BorderColor);
    }

    [Fact]
    public void Popups_AreStyledWhenShown()
    {
        _window.ThemeMode = ThemeMode.Dark;
        var box = MessageBox.Show(_window, "Hi");

        Assert.Equal(Hex(0x2B2B2B), box.BackgroundColor);
    }

    [Fact]
    public void XName_IsTheId_InGeneratedAndLoadedLayouts()
    {
        var generated = new TestWindow { TextMeasurer = new FakeRenderContext() };
        generated.Stylesheets.Add(Stylesheet.Parse("#ok { background-color: Red; }"));
        generated.PerformLayout();
        Assert.Equal("ok", generated.Ok.Id);
        Assert.Equal(Color.Red, generated.Ok.BackgroundColor);

        var registry = ControlRegistry.CreateDefault();
        registry.Register(() => new CustomControl());
        var loaded = LayoutLoader.Load(
            "<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Button x:Name='ok' /><Button x:Name='b' Id='other' /></Window>", registry);

        Assert.Equal("ok", loaded.Root.Children[0].Control.Id);
        Assert.Equal("other", loaded.Root.Children[1].Control.Id);
        Assert.DoesNotContain("Id=", LayoutWriter.Write(loaded).Replace("Id=\"other\"", ""));
    }

    [Theory]
    [InlineData("Button { color: Red; ", 1)]
    [InlineData("Button {}\nButton > Label { color: Red; }", 2)]
    [InlineData("\n\n@import url(x.css) { }", 3)]
    [InlineData("Button { color }", 1)]
    [InlineData("Button { color: ; }", 1)]
    [InlineData("Button { } }", 1)]
    [InlineData("/* never closed", 1)]
    public void InvalidCss_ThrowsWithTheLine(string css, int line)
    {
        var ex = Assert.Throws<StylesheetException>(() => Stylesheet.Parse(css));
        Assert.Equal(line, ex.Line);
    }

    [Fact]
    public void SampleAppStylesheet_Parses()
    {
        var css = File.ReadAllText(Path.Combine(TestsDirectory(), "..", "SampleHelioApp", "Styles.css"));
        _panel.StyleClass = "card green";

        Css(css);

        Assert.Equal(Hex(0xE6F5E6), _panel.BackgroundColor);
        Assert.Equal(15, _inner.FontSize);
    }

    [Fact]
    public void CommentsAndCommaLists_Parse()
    {
        Css("/* theme */ Label, Button /* both */ { color: Red; /* inline */ }");

        Assert.Equal(Color.Red, _label.TextColor);
        Assert.Equal(Color.Red, _button.TextColor);
    }

    [Fact]
    public void CachedStyles_FollowStateClassAndAncestorChanges()
    {
        Css("""
            Button { background-color: #000001; }
            Button:hover { background-color: #000002; }
            .big { font-size: 30; }
            Panel.dark Label { color: #000003; }
            """);
        var twin = new Button { Position = new(10, 100), Size = new(100, 30) };
        _window.Add(twin);
        _window.PerformLayout();
        Assert.Equal(Hex(1), _button.BackgroundColor);

        _window.HandleMouseMove(new(20, 20));
        _window.PerformLayout();
        Assert.Equal(Hex(2), _button.BackgroundColor);
        Assert.Equal(Hex(1), twin.BackgroundColor); // same signature before, different state now

        _button.StyleClass = "big";
        _window.PerformLayout();
        Assert.Equal(30, _button.FontSize);
        Assert.Equal(14, twin.FontSize);

        // an ancestor's class changes its descendants' match
        Assert.NotEqual(Hex(3), _inner.TextColor);
        _panel.StyleClass = "dark";
        _window.PerformLayout();
        Assert.Equal(Hex(3), _inner.TextColor);

        // a sheet added after the first layout is picked up
        _window.Stylesheets.Add(Stylesheet.Parse("Label { font-size: 22; }"));
        _window.PerformLayout();
        Assert.Equal(22, _label.FontSize);
    }
}
