using System.Numerics;
using Helio.Controls;

namespace Helio.Tests;

public class TextBoxTests
{
    private readonly Window _window = new() { Size = new(400, 300) };
    // inner width 200 - 8 - 1 = 191 px, about 23 chars at 8 px each
    private readonly TextBox _box = new() { Position = new(0, 0), Size = new(200, 24) };

    public TextBoxTests()
    {
        _window.Add(_box);
        _window.Focus(_box);
        _window.Draw(new FakeRenderContext());
    }

    private void Type(string text)
    {
        _window.HandleTextInput(text);
        _window.Draw(new FakeRenderContext());
    }

    [Fact]
    public void ShiftArrows_Select_AndTypingReplacesSelection()
    {
        Type("hello world");
        _window.HandleKeyDown(Key.Left, KeyModifiers.Shift);
        _window.HandleKeyDown(Key.Left, KeyModifiers.Shift);
        Assert.Equal("ld", _box.SelectedText);

        Type("k");
        Assert.Equal("hello work", _box.Text);
        Assert.Equal(0, _box.SelectionLength);
    }

    [Fact]
    public void ArrowWithoutShift_CollapsesSelectionToItsEdge()
    {
        Type("abcdef");
        _box.Select(1, 3);
        _window.HandleKeyDown(Key.Left);
        Assert.Equal((1, 0), (_box.SelectionStart, _box.SelectionLength));

        _box.Select(1, 3);
        _window.HandleKeyDown(Key.Right);
        Assert.Equal((4, 0), (_box.SelectionStart, _box.SelectionLength));
    }

    [Fact]
    public void Clipboard_CopyCutPaste()
    {
        Type("one two");
        _window.HandleKeyDown(Key.A, KeyModifiers.Control);
        _window.HandleKeyDown(Key.C, KeyModifiers.Control);
        Assert.Equal("one two", _window.Clipboard.Text);

        _box.Select(0, 4);
        _window.HandleKeyDown(Key.X, KeyModifiers.Control);
        Assert.Equal("two", _box.Text);
        Assert.Equal("one ", _window.Clipboard.Text);

        _window.HandleKeyDown(Key.End);
        _window.HandleKeyDown(Key.V, KeyModifiers.Control);
        Assert.Equal("twoone ", _box.Text);
    }

    [Fact]
    public void Paste_InSingleLine_KeepsFirstLine()
    {
        _window.Clipboard.Text = "first\r\nsecond";
        _window.HandleKeyDown(Key.V, KeyModifiers.Control);
        Assert.Equal("first", _box.Text);
    }

    [Fact]
    public void ControlArrows_AndControlBackspace_MoveByWord()
    {
        Type("alpha beta gamma");
        _window.HandleKeyDown(Key.Left, KeyModifiers.Control);
        Assert.Equal(11, _box.SelectionStart);
        _window.HandleKeyDown(Key.Left, KeyModifiers.Control);
        Assert.Equal(6, _box.SelectionStart);
        _window.HandleKeyDown(Key.Right, KeyModifiers.Control);
        Assert.Equal(11, _box.SelectionStart);

        _window.HandleKeyDown(Key.Backspace, KeyModifiers.Control);
        Assert.Equal("alpha gamma", _box.Text);
    }

    [Fact]
    public void Caret_StepsOverSurrogatePairsAndCombiningMarks()
    {
        Type("a😀é");
        _window.HandleKeyDown(Key.Backspace);
        Assert.Equal("a😀", _box.Text);
        _window.HandleKeyDown(Key.Left);
        Assert.Equal(1, _box.SelectionStart);
        _window.HandleKeyDown(Key.Delete);
        Assert.Equal("a", _box.Text);
    }

    [Fact]
    public void Click_PlacesCaret_AndDragSelects()
    {
        Type("abcdefgh");
        // text starts at x = 4, 8 px per char; x = 22 is nearest the boundary after "ab"
        _window.HandleMouseDown(new(22, 12), MouseButton.Left);
        Assert.Equal((2, 0), (_box.SelectionStart, _box.SelectionLength));

        _window.HandleMouseMove(new(45, 12));
        _window.HandleMouseUp(new(45, 12), MouseButton.Left);
        Assert.Equal("cde", _box.SelectedText);

        _window.HandleMouseDown(new(13, 12), MouseButton.Left, KeyModifiers.Shift);
        Assert.Equal("b", _box.SelectedText);
    }

    [Fact]
    public void ReadOnly_BlocksEditingButAllowsCopy()
    {
        _box.Text = "fixed";
        _box.ReadOnly = true;
        Type("x");
        _window.HandleKeyDown(Key.Backspace);
        _window.HandleKeyDown(Key.A, KeyModifiers.Control);
        _window.HandleKeyDown(Key.X, KeyModifiers.Control);
        _window.HandleKeyDown(Key.C, KeyModifiers.Control);

        Assert.Equal("fixed", _box.Text);
        Assert.Equal("fixed", _window.Clipboard.Text);
    }

    [Fact]
    public void MaxLength_LimitsTypingAndPaste()
    {
        _box.MaxLength = 5;
        Type("abc");
        _window.Clipboard.Text = "defgh";
        _window.HandleKeyDown(Key.V, KeyModifiers.Control);
        Assert.Equal("abcde", _box.Text);

        Type("z");
        Assert.Equal("abcde", _box.Text);
    }

    [Fact]
    public void Placeholder_ShowsOnlyWhileEmpty()
    {
        _box.PlaceholderText = "Search";
        var ctx = new FakeRenderContext();
        _box.Draw(ctx);
        Assert.Equal("Search", Assert.Single(ctx.Texts).Text);

        Type("a");
        ctx = new FakeRenderContext();
        _box.Draw(ctx);
        Assert.Equal("a", Assert.Single(ctx.Texts).Text);
    }

    [Fact]
    public void Multiline_EnterBreaksLines_AndUpDownKeepColumn()
    {
        _box.Multiline = true;
        _box.Size = new(200, 100);
        Type("abc");
        _window.HandleKeyDown(Key.Enter);
        Type("defgh");

        Assert.Equal("abc\ndefgh", _box.Text);
        _window.HandleKeyDown(Key.Left);
        _window.HandleKeyDown(Key.Left);
        _window.HandleKeyDown(Key.Up);
        // column 3 on the first line is its end
        Assert.Equal(3, _box.SelectionStart);

        _window.HandleKeyDown(Key.Down);
        Assert.Equal(7, _box.SelectionStart);
        _window.HandleKeyDown(Key.Home);
        Assert.Equal(4, _box.SelectionStart);
    }

    [Fact]
    public void Multiline_WrapsAtSpaces()
    {
        _box.Multiline = true;
        _box.Size = new(89, 100); // inner 80 px = 10 chars
        Type("hello brave new world");

        var ctx = new FakeRenderContext();
        _box.Draw(ctx);
        Assert.Equal(["hello ", "brave new ", "world"], ctx.Texts.Select(x => x.Text));
        // line height 14, top padding 4
        Assert.Equal([4f, 18f, 32f], ctx.Texts.Select(x => x.Position.Y));
    }

    [Fact]
    public void Multiline_BreaksWordsLongerThanTheBox()
    {
        _box.Multiline = true;
        _box.Size = new(41, 100); // inner 32 px = 4 chars
        Type("abcdefghij");

        var ctx = new FakeRenderContext();
        _box.Draw(ctx);
        Assert.Equal(["abcd", "efgh", "ij"], ctx.Texts.Select(x => x.Text));
    }

    [Fact]
    public void Multiline_WheelScrolls_AndTypingScrollsBackToCaret()
    {
        _box.Multiline = true;
        _box.Size = new(200, 50); // 42 px of text = 3 lines of 14
        Type(string.Join("\n", Enumerable.Range(0, 10)));

        var ctx = new FakeRenderContext();
        _box.Draw(ctx);
        float bottom = ctx.Texts.Single(x => x.Text == "9").Position.Y;
        Assert.Equal(4 + 42 - 14, bottom);

        _window.HandleMouseMove(new(10, 10));
        _window.HandleMouseWheel(new(0, 10));
        ctx = new FakeRenderContext();
        _box.Draw(ctx);
        Assert.Equal(4, ctx.Texts.Single(x => x.Text == "0").Position.Y);

        Type("x");
        ctx = new FakeRenderContext();
        _box.Draw(ctx);
        Assert.Equal(bottom, ctx.Texts.Single(x => x.Text == "9x").Position.Y);
    }

    [Fact]
    public void SingleLine_LetsWheelBubble()
    {
        var scroll = new ScrollPanel { Size = new(100, 50) };
        _window.Add(scroll);
        scroll.Add(new Panel { Size = new(10, 500) });
        var box = new TextBox { Size = new(80, 24) };
        scroll.Add(box);
        _window.Draw(new FakeRenderContext());

        _window.HandleMouseMove(new(10, 10));
        _window.HandleMouseWheel(new(0, -1));
        Assert.NotEqual(0, scroll.ScrollOffset.Y);
    }
}
