using System.Drawing;
using System.Globalization;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Controls.Styling;

namespace Helio.Tests;

public class InputTests
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    private readonly Window _window = new() { Size = new(400, 300), TextMeasurer = new FakeRenderContext() };

    private T Add<T>(T control) where T : Control
    {
        _window.Add(control);
        _window.Focus(control);
        return control;
    }

    private void Type(string text)
    {
        foreach (var c in text)
            _window.HandleTextInput(c.ToString());
    }

    [Fact]
    public void NumericUpDown_FormatsCurrencyByCulture_AndParsesWhatItShows()
    {
        var price = new NumericUpDown { Culture = "es-ES", Format = "C2", Maximum = 10000, Value = 1234.5m, Size = new(150, 26) };
        Assert.Equal(1234.5m.ToString("C2", Spanish), price.Text);

        Add(price);
        Type("12.5"); // a keypad '.' becomes the Spanish ','
        Assert.Equal("12,5", price.Text);
        Assert.Equal(12.5m, price.Value);

        _window.Focus(null);
        Assert.Equal(12.5m.ToString("C2", Spanish), price.Text);
        Assert.False(price.HasInputError);
    }

    [Fact]
    public void NumericUpDown_KeepsValueWhileTextIsInvalid_AndRestoresItOnLeave()
    {
        var number = Add(new NumericUpDown { Culture = "en-US", DecimalPlaces = 2, Value = 3, Size = new(100, 26) });
        Type("abc");
        Assert.True(number.HasInputError);
        Assert.Equal(3, number.Value);

        _window.Focus(null);
        Assert.Equal("3.00", number.Text);
        Assert.False(number.HasInputError);
    }

    [Fact]
    public void NumericUpDown_WithoutButtons_UsesTheWholeWidthForText()
    {
        var number = Add(new NumericUpDown { ShowButtons = false, Value = 5, Size = new(100, 26) });
        _window.HandleMouseDown(new(95, 5), MouseButton.Left);
        _window.HandleMouseUp(new(95, 5), MouseButton.Left);
        Assert.Equal(5, number.Value);
    }

    [Fact]
    public void Layouts_SetDecimalProperties()
    {
        var root = LayoutLoader.Load("""
            <Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'>
                <NumericUpDown Increment='0.25' Value='2.75' Maximum='1000000.5' />
            </Window>
            """, ControlRegistry.CreateDefault()).Root;

        var number = (NumericUpDown)root.Children[0].Control;
        Assert.Equal((0.25m, 2.75m, 1000000.5m), (number.Increment, number.Value, number.Maximum));
        Assert.Equal("2.75", LayoutValues.Format(number.Value));
    }

    [Fact]
    public void MaskedTextBox_InsertsLiterals_AndDropsCharactersThatDontFit()
    {
        var phone = Add(new MaskedTextBox { Mask = "000 00 00 00", Size = new(150, 26) });
        Type("61x2345678");
        Assert.Equal("612 34 56 78", phone.Text);
        Assert.Equal("612345678", phone.RawText);
        Assert.True(phone.IsMaskCompleted);

        // extra characters past the mask are dropped
        Type("9");
        Assert.Equal("612 34 56 78", phone.Text);
    }

    [Fact]
    public void MaskedTextBox_ReportsIncompleteInputOnlyAfterLeaving()
    {
        var zip = Add(new MaskedTextBox { Mask = "00000", Size = new(100, 26) });
        Type("280");
        Assert.False(zip.HasInputError);

        _window.Focus(null);
        Assert.True(zip.HasInputError);

        zip.Text = "";
        Assert.False(zip.HasInputError);
    }

    [Fact]
    public void MaskedTextBox_PasteKeepsOnlyFittingCharacters()
    {
        var nif = Add(new MaskedTextBox { Mask = "00000000L", Size = new(120, 26) });
        _window.Clipboard.Text = "12.345.678-Z";
        _window.HandleKeyDown(Key.V, KeyModifiers.Control);
        Assert.Equal("12345678Z", nif.Text);
        Assert.Equal(9, nif.SelectionStart);
    }

    [Fact]
    public void MaskedTextBox_BackspaceAndMidInsert_KeepCaretOnTypedCharacters()
    {
        var date = Add(new MaskedTextBox { Mask = "00/00/0000", Size = new(120, 26) });
        Type("1203");
        Assert.Equal("12/03", date.Text);

        _window.HandleKeyDown(Key.Backspace);
        Assert.Equal("12/0", date.Text);
        Assert.Equal(4, date.SelectionStart);

        _window.HandleKeyDown(Key.Home);
        Type("3");
        Assert.Equal("31/20", date.Text);
        Assert.Equal(1, date.SelectionStart);
    }

    [Fact]
    public void MaskedTextBox_ShowsTheMaskAsPlaceholder()
    {
        Add(new MaskedTextBox { Mask = "000 00", Size = new(120, 26) });
        var ctx = new FakeRenderContext();
        _window.Draw(ctx);
        Assert.Contains(ctx.Texts, x => x.Text == "___ __");
    }

    [Fact]
    public void DatePicker_ParsesOnEnter_StepsByDay_AndKeepsInvalidText()
    {
        var picker = Add(new DatePicker { Culture = "es-ES", Size = new(130, 26) });
        Type("05/03/2026");
        Assert.Null(picker.Value);

        _window.HandleKeyDown(Key.Enter);
        Assert.Equal(new DateTime(2026, 3, 5), picker.Value);

        _window.HandleKeyDown(Key.Up);
        Assert.Equal(new DateTime(2026, 3, 6).ToString("d", Spanish), picker.Text);

        picker.SelectAll();
        Type("32/13/2026");
        _window.Focus(null);
        Assert.Equal(new DateTime(2026, 3, 6), picker.Value);
        Assert.True(picker.HasInputError);

        picker.Text = "";
        _window.Focus(picker);
        _window.Focus(null);
        Assert.Null(picker.Value);
    }

    [Fact]
    public void DatePicker_CalendarPopup_PicksWithKeyboard()
    {
        var picker = Add(new DatePicker { Culture = "es-ES", Value = new DateTime(2026, 3, 5), Size = new(130, 26) });
        _window.HandleKeyDown(Key.F4);
        Assert.True(picker.IsDroppedDown);
        var calendar = Assert.IsType<MonthCalendar>(_window.Focused);

        _window.HandleKeyDown(Key.Down);
        _window.HandleKeyDown(Key.Right);
        _window.HandleKeyDown(Key.Enter);

        Assert.Equal(new DateTime(2026, 3, 13), picker.Value);
        Assert.False(picker.IsDroppedDown);
        Assert.Same(picker, _window.Focused);
        Assert.Equal(new DateTime(2026, 3, 13), calendar.SelectedDate);
    }

    [Fact]
    public void MonthCalendar_StartsWeeksOnTheCulturesFirstDay_AndPicksByClick()
    {
        // March 2026 starts on a Sunday; Spanish weeks start on Monday, so the grid starts on Monday 23 February
        var calendar = new MonthCalendar { Culture = "es-ES", DisplayMonth = new DateTime(2026, 3, 1) };
        DateTime? picked = null;
        calendar.DateSelected += (_, _) => picked = calendar.SelectedDate;
        Add(calendar);

        // first cell: header 28 + day names 20, cells 32 wide
        _window.HandleMouseDown(new(16, 60), MouseButton.Left);
        Assert.Equal(new DateTime(2026, 2, 23), picked);

        // the right arrow in the header shows the next month
        _window.HandleMouseDown(new(210, 14), MouseButton.Left);
        Assert.Equal(new DateTime(2026, 3, 1), calendar.DisplayMonth);
        _window.HandleKeyDown(Key.PageDown);
        Assert.Equal(new DateTime(2026, 3, 23), calendar.SelectedDate);
    }

    [Fact]
    public void ErrorText_MarksControlInvalid_AndShowsBelowItWhileFocused()
    {
        _window.Stylesheets.Add(Stylesheet.Parse("TextBox:invalid { border-color: #FF0000; }"));
        var box = Add(new TextBox { Size = new(100, 26), ErrorText = "Required" });
        var ctx = new FakeRenderContext();
        _window.Draw(ctx);

        Assert.Equal(Color.FromArgb(255, 0, 0), box.BorderColor);
        Assert.Contains(ctx.Texts, x => x.Text == "Required");

        _window.Focus(null);
        ctx = new FakeRenderContext();
        _window.Draw(ctx);
        Assert.DoesNotContain(ctx.Texts, x => x.Text == "Required");
    }

    [Fact]
    public void Enter_CommitsTheFocusedFieldBeforeClickingTheDefaultButton()
    {
        var picker = new DatePicker { Culture = "es-ES", Size = new(130, 26) };
        DateTime? seen = null;
        var ok = new Button { IsDefault = true };
        ok.Click += (_, _) => seen = picker.Value;
        _window.Add(ok);
        Add(picker);

        Type("01/02/2026");
        _window.HandleKeyDown(Key.Enter);

        Assert.Equal(new DateTime(2026, 2, 1), seen);
        Assert.Same(picker, _window.Focused);
    }
}
