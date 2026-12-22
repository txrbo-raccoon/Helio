using System.Drawing;
using System.Globalization;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Date box: type a date in the culture's format or pick one from the calendar its button (or F4, Alt+Down) drops down.
/// Typed text becomes <see cref="Value"/> on Enter or when leaving the box; Up/Down move the date by a day.
/// </summary>
public class DatePicker : TextBox
{
    private const float ButtonWidth = 22;

    /// <summary>
    /// .NET date format such as "d" (the culture's short date) or "dd/MM/yyyy"
    /// </summary>
    public string Format { get; set; } = "d";

    /// <summary>
    /// Culture name for formatting, parsing and the calendar; empty uses the current culture
    /// </summary>
    public string Culture { get; set; } = "";

    private Color? _buttonColor;
    public Color ButtonColor { get => _buttonColor ?? Styled(nameof(ButtonColor), Color.Empty); set => _buttonColor = value; }

    private DateTime? _value;

    /// <summary>
    /// Date only; null when the box is empty
    /// </summary>
    public DateTime? Value
    {
        get => _value;
        set
        {
            value = value?.Date;
            bool changed = _value != value;
            _value = value;
            ShowValue();
            if (changed)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ValueChanged;

    private readonly MonthCalendar _calendar = new();

    public bool IsDroppedDown { get; private set; }

    public DatePicker()
    {
        _calendar.DateSelected += (_, _) =>
        {
            Value = _calendar.SelectedDate;
            Close();
        };
    }

    private CultureInfo CultureInfo => Cultures.Get(Culture);

    private bool TryParse(string text, out DateTime? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;

        if (!DateTime.TryParseExact(text.Trim(), Format, CultureInfo, DateTimeStyles.AllowWhiteSpaces, out var exact)
            && !DateTime.TryParse(text, CultureInfo, DateTimeStyles.AllowWhiteSpaces, out exact))
            return false;

        value = exact;
        return true;
    }

    /// <summary>
    /// Text that isn't a date while the box isn't being edited
    /// </summary>
    public override bool HasInputError => !IsFocused && !TryParse(Text, out _);

    protected override float ButtonsWidth => ButtonWidth;

    private void ShowValue() => Text = _value?.ToString(Format, CultureInfo) ?? "";

    // invalid text stays so it can be fixed; it shows as :invalid
    private void Commit()
    {
        if (TryParse(Text, out var value))
            Value = value;
    }

    public void Open()
    {
        if (IsDroppedDown || Root is not Window window)
            return;

        Commit();
        _calendar.Culture = Culture;
        _calendar.SelectedDate = Value;
        if (Value is null)
            _calendar.DisplayMonth = DateTime.Today;

        IsDroppedDown = true;
        window.ShowPopup(_calendar, AbsolutePosition + new Vector2(0, Size.Y), owner: this, closed: () =>
        {
            IsDroppedDown = false;
            window.Focus(this);
        });
        window.Focus(_calendar);
    }

    public void Close()
    {
        if (IsDroppedDown && Root is Window window)
            window.ClosePopup(_calendar);
    }

    protected internal override void OnKeyDown(Key key)
    {
        var modifiers = (Root as Window)?.Modifiers ?? KeyModifiers.None;
        switch (key)
        {
            case Key.F4:
            case Key.Down when modifiers == KeyModifiers.Alt:
                Open();
                break;
            case Key.Up or Key.Down:
                Commit();
                Value = (Value ?? DateTime.Today).AddDays(key == Key.Up ? 1 : -1);
                SelectAll();
                break;
            case Key.Enter:
                Commit();
                break;
            default:
                base.OnKeyDown(key);
                break;
        }
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (position.X - AbsolutePosition.X >= Size.X - ButtonWidth)
        {
            if (button != MouseButton.Left)
                return;

            if (IsDroppedDown)
                Close();
            else
                Open();
            return;
        }

        base.OnMouseDown(position, button);
    }

    protected internal override void OnLostFocus()
    {
        if (!IsDroppedDown)
            Commit();
    }

    // looks focused while its calendar has the focus
    protected internal override bool HasPseudoClass(string name) => name == "focused" ? IsFocused || IsDroppedDown : base.HasPseudoClass(name);

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);

        var pos = AbsolutePosition;
        var button = pos + new Vector2(Size.X - ButtonWidth, 0);
        ctx.FillRect(button, new Vector2(ButtonWidth, Size.Y), ButtonColor);

        // a small calendar page: frame, header bar and two rows of days
        var page = button + new Vector2(ButtonWidth / 2 - 6, Size.Y / 2 - 6);
        ctx.DrawRect(page, new Vector2(12, 12), TextColor);
        ctx.FillRect(page, new Vector2(12, 3), TextColor);
        for (int row = 0; row < 2; row++)
        for (int column = 0; column < 3; column++)
            ctx.FillRect(page + new Vector2(2 + column * 3, 5 + row * 3), new Vector2(2, 2), TextColor);

        ctx.DrawRect(pos, Size, BorderColor);
    }
}
