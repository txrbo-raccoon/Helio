using System.Collections;
using System.Drawing;
using System.Globalization;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// A <see cref="DataGrid"/> column: header, width and how cells are read, drawn and edited.
/// Subclass it for custom cells: override <see cref="DrawCell"/>, and <see cref="CreateEditor"/>/<see cref="ReadEditor"/> to edit them.
/// </summary>
public abstract class DataGridColumn
{
    private const float TextInset = 4;

    public string Header { get; set; } = "";
    public float Width { get; set; } = 100;
    public float MinWidth { get; set; } = 24;
    public bool CanSort { get; set; } = true;
    public bool CanResize { get; set; } = true;

    /// <summary>
    /// Reads the cell value from a row item
    /// </summary>
    public Func<object, object?>? Value { get; set; }

    /// <summary>
    /// Writes an edited value back to a row item; null makes the column read-only
    /// </summary>
    public Action<object, object?>? SetValue { get; set; }

    public bool IsReadOnly => SetValue is null;

    /// <summary>
    /// Sets <see cref="Value"/> and <see cref="SetValue"/> for rows of type <typeparamref name="TRow"/>
    /// </summary>
    public DataGridColumn Bind<TRow>(Func<TRow, object?> value, Action<TRow, object?>? setValue = null)
    {
        Value = row => value((TRow)row);
        SetValue = setValue is null ? null : (row, v) => setValue((TRow)row, v);
        return this;
    }

    /// <summary>
    /// Text a cell shows for a value
    /// </summary>
    public virtual string FormatValue(object? value) => value?.ToString() ?? "";

    /// <summary>
    /// Whether the header and cell text sit on the right, as numbers do
    /// </summary>
    protected internal virtual bool AlignRight => false;

    /// <summary>
    /// Sort order of two cell values; nulls first, then <see cref="IComparable"/>
    /// </summary>
    protected internal virtual int Compare(object? a, object? b) => Comparer.Default.Compare(a, b);

    protected internal virtual void DrawCell(IRenderContext ctx, object? value, Vector2 position, Vector2 size, Color color, int fontSize) =>
        DrawText(ctx, FormatValue(value), position, size, color, fontSize, AlignRight);

    /// <summary>
    /// Text vertically centered and clipped to the cell
    /// </summary>
    protected internal static void DrawText(IRenderContext ctx, string text, Vector2 position, Vector2 size, Color color, int fontSize, bool alignRight)
    {
        var measured = ctx.MeasureText(text, fontSize);
        float x = alignRight ? size.X - TextInset - measured.X : TextInset;
        ctx.PushClip(position, size);
        ctx.DrawText(text, position + new Vector2(x, (size.Y - measured.Y) / 2), color, fontSize);
        ctx.PopClip();
    }

    /// <summary>
    /// Control that edits a value in place, or null when cells aren't edited through a control
    /// </summary>
    protected internal virtual Control? CreateEditor(object? value) => null;

    /// <summary>
    /// Value to write back from an editor made by <see cref="CreateEditor"/>
    /// </summary>
    protected internal virtual object? ReadEditor(Control editor, object? oldValue) => oldValue;
}

/// <summary>
/// Text cells edited with a <see cref="TextBox"/>
/// </summary>
public class DataGridTextColumn : DataGridColumn
{
    protected internal override Control CreateEditor(object? value) => new TextBox { Text = FormatValue(value) };

    protected internal override object ReadEditor(Control editor, object? oldValue) => ((TextBox)editor).Text;
}

/// <summary>
/// Right-aligned numbers formatted by culture, edited with a <see cref="NumericUpDown"/>.
/// The edited value is converted back to the type the cell had (int, double, decimal...).
/// </summary>
public class DataGridNumberColumn : DataGridColumn
{
    /// <summary>
    /// .NET numeric format such as "N2" or "C2"; empty shows the number as it is
    /// </summary>
    public string Format { get; set; } = "";

    /// <summary>
    /// Culture name such as "es-ES"; empty uses the current culture
    /// </summary>
    public string Culture { get; set; } = "";

    public decimal Minimum { get; set; } = decimal.MinValue;
    public decimal Maximum { get; set; } = decimal.MaxValue;

    protected internal override bool AlignRight => true;

    public override string FormatValue(object? value) =>
        value is IFormattable number ? number.ToString(Format.Length > 0 ? Format : null, Cultures.Get(Culture)) : value?.ToString() ?? "";

    protected internal override Control CreateEditor(object? value)
    {
        decimal number = value is IConvertible convertible ? convertible.ToDecimal(CultureInfo.InvariantCulture) : 0;
        return new NumericUpDown
        {
            ShowButtons = false,
            Culture = Culture,
            Format = Format,
            DecimalPlaces = number.Scale,
            Minimum = Minimum,
            Maximum = Maximum,
            Value = number
        };
    }

    protected internal override object? ReadEditor(Control editor, object? oldValue)
    {
        decimal number = ((NumericUpDown)editor).Value;
        return oldValue is IConvertible and not decimal ? Convert.ChangeType(number, oldValue.GetType(), CultureInfo.InvariantCulture) : number;
    }
}

/// <summary>
/// Boolean cells drawn as a check box; a click or Space toggles them
/// </summary>
public class DataGridCheckColumn : DataGridColumn
{
    private const float Box = 13;

    protected internal override void DrawCell(IRenderContext ctx, object? value, Vector2 position, Vector2 size, Color color, int fontSize)
    {
        var box = position + new Vector2((size.X - Box) / 2, (size.Y - Box) / 2);
        ctx.DrawRect(box, new Vector2(Box), color);
        if (value is true)
            ctx.FillRect(box + new Vector2(3), new Vector2(Box - 6), color);
    }
}

/// <summary>
/// Cells picked from <see cref="Items"/> with a <see cref="ComboBox"/> that opens when editing starts
/// </summary>
public class DataGridComboColumn : DataGridColumn
{
    public List<string> Items { get; } = [];

    protected internal override Control CreateEditor(object? value)
    {
        var combo = new ComboBox();
        combo.Items.AddRange(Items);
        combo.SelectedIndex = Items.IndexOf(FormatValue(value));
        return combo;
    }

    protected internal override object? ReadEditor(Control editor, object? oldValue) => ((ComboBox)editor).SelectedItem ?? oldValue;
}
