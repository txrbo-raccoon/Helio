using System.Drawing;
using System.Globalization;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Number box: type a number, click the arrows, Up/Down keys or the wheel. The value follows valid text while typing;
/// leaving the box, Enter or a step rewrites the text from the value. With <see cref="Format"/> "C2" it is a currency box.
/// </summary>
public class NumericUpDown : TextBox
{
    private const float SpinWidth = 18;

    // the setters below refresh the text, so layouts can set them in any order
    private decimal _minimum;
    public decimal Minimum { get => _minimum; set { _minimum = value; Refresh(); } }
    private decimal _maximum = 100;
    public decimal Maximum { get => _maximum; set { _maximum = value; Refresh(); } }
    public decimal Increment { get; set; } = 1;

    private int _decimalPlaces;

    /// <summary>
    /// Digits shown after the decimal point when <see cref="Format"/> is empty
    /// </summary>
    public int DecimalPlaces { get => _decimalPlaces; set { _decimalPlaces = value; Refresh(); } }

    private string _format = "";

    /// <summary>
    /// .NET numeric format such as "N2" (thousands separators) or "C2" (currency); empty uses fixed <see cref="DecimalPlaces"/>
    /// </summary>
    public string Format { get => _format; set { _format = value; Refresh(); } }

    private string _culture = "";

    /// <summary>
    /// Culture name for formatting and parsing, such as "es-ES"; empty uses the current culture
    /// </summary>
    public string Culture { get => _culture; set { _culture = value; Refresh(); } }

    public bool ShowButtons { get; set; } = true;

    private Color? _buttonColor;
    public Color ButtonColor { get => _buttonColor ?? Styled(nameof(ButtonColor), Color.Empty); set => _buttonColor = value; }

    private decimal _value;
    // set while the value changes from typing, so the text being typed isn't rewritten
    private bool _typing;

    /// <summary>
    /// Kept between <see cref="Minimum"/> and <see cref="Maximum"/> when read, so the three can be set in any order
    /// </summary>
    public decimal Value
    {
        get => Math.Clamp(_value, Minimum, Math.Max(Minimum, Maximum));
        set
        {
            decimal old = Value;
            _value = value;
            if (!_typing)
                ShowValue();
            if (Value != old)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ValueChanged;

    public NumericUpDown()
    {
        KeyboardKind = KeyboardKind.Number;
        ShowValue();
        TextChanged += (_, _) =>
        {
            if (_typing || !TryParse(Text, out var value))
                return;

            _typing = true;
            Value = value;
            _typing = false;
        };
    }

    internal CultureInfo CultureInfo => Cultures.Get(Culture);

    private string FormatValue(decimal value) => value.ToString(Format.Length > 0 ? Format : "F" + Math.Clamp(DecimalPlaces, 0, 28), CultureInfo);

    // currency style takes symbols, group separators and signs on either side
    private bool TryParse(string text, out decimal value) => decimal.TryParse(text, NumberStyles.Currency, CultureInfo, out value);

    /// <summary>
    /// Text that doesn't parse as a number
    /// </summary>
    public override bool HasInputError => !TryParse(Text, out _);

    protected override float ButtonsWidth => ShowButtons ? SpinWidth : 0;

    private void ShowValue()
    {
        _typing = true;
        Text = FormatValue(Value);
        _typing = false;
    }

    // text being typed stays until the box is left
    private void Refresh()
    {
        if (!IsFocused)
            ShowValue();
    }

    private void Step(int direction)
    {
        Value += direction * Increment;
        ShowValue();
        SelectAll();
    }

    protected internal override void OnTextInput(string text)
    {
        // keypads type '.' even where the decimal separator is ','
        var separators = CultureInfo.NumberFormat;
        if (text == "." && separators.NumberDecimalSeparator != "." && separators.NumberGroupSeparator == ".")
            text = separators.NumberDecimalSeparator;

        base.OnTextInput(text);
    }

    protected internal override void OnKeyDown(Key key)
    {
        switch (key)
        {
            case Key.Up: Step(1); break;
            case Key.Down: Step(-1); break;
            case Key.Enter or Key.Escape: ShowValue(); SelectAll(); break;
            default: base.OnKeyDown(key); break;
        }
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        var local = position - AbsolutePosition;
        if (ShowButtons && local.X >= Size.X - SpinWidth)
        {
            if (button == MouseButton.Left)
                Step(local.Y < Size.Y / 2 ? 1 : -1);
            return;
        }

        base.OnMouseDown(position, button);
    }

    protected internal override bool OnMouseWheel(Vector2 delta)
    {
        Step(Math.Sign(delta.Y));
        return true;
    }

    protected internal override void OnGotFocus() => SelectAll();

    protected internal override void OnLostFocus() => ShowValue();

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);
        if (!ShowButtons)
            return;

        var pos = AbsolutePosition;
        var buttons = pos + new Vector2(Size.X - SpinWidth, 0);
        ctx.FillRect(buttons, new Vector2(SpinWidth, Size.Y), ButtonColor);
        ctx.FillRect(buttons + new Vector2(0, Size.Y / 2), new Vector2(SpinWidth, 1), BorderColor);
        Shapes.FillArrow(ctx, buttons + new Vector2(SpinWidth / 2, Size.Y / 4), up: true, TextColor);
        Shapes.FillArrow(ctx, buttons + new Vector2(SpinWidth / 2, Size.Y * 3 / 4), up: false, TextColor);
        ctx.DrawRect(pos, Size, BorderColor);
    }
}

internal static class Cultures
{
    /// <summary>
    /// The named culture, or the current one for an empty or unknown name
    /// </summary>
    public static CultureInfo Get(string name)
    {
        if (name.Length == 0)
            return CultureInfo.CurrentCulture;

        try
        {
            return CultureInfo.GetCultureInfo(name);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.CurrentCulture;
        }
    }
}
