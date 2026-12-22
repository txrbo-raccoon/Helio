using System.Drawing;
using System.Globalization;
using System.Numerics;

namespace Helio.Controls.Layout;

/// <summary>
/// Converts layout attribute text to a value; false when the text is invalid
/// </summary>
public delegate bool LayoutParser<T>(string text, out T value);

/// <summary>
/// A control property a layout can set, with the same text format as the source generator
/// </summary>
public abstract class LayoutProperty(string name)
{
    public string Name => name;
    public abstract Type ValueType { get; }
    public abstract object? GetValue(Control control);
    public abstract void SetValue(Control control, object? value);
    public abstract bool TryParse(string text, out object? value);

    /// <summary>
    /// Current value as layout attribute text
    /// </summary>
    public string Format(Control control) => LayoutValues.Format(GetValue(control));
}

internal sealed class LayoutProperty<TControl, TValue>(string name, Func<TControl, TValue> get, Action<TControl, TValue> set, LayoutParser<TValue> parse)
    : LayoutProperty(name) where TControl : Control
{
    public override Type ValueType => typeof(TValue);
    public override object? GetValue(Control control) => get((TControl)control);
    public override void SetValue(Control control, object? value) => set((TControl)control, (TValue)value!);

    public override bool TryParse(string text, out object? value)
    {
        bool ok = parse(text, out var parsed);
        value = ok ? parsed : null;
        return ok;
    }
}

/// <summary>
/// Parsers for every type a layout supports: string, bool, int, float, decimal, enums, Vector2, Color and string lists
/// </summary>
public static class LayoutValues
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>
    /// Parser for <typeparamref name="T"/>, or null when layouts can't set that type
    /// </summary>
    public static LayoutParser<T>? ParserFor<T>()
    {
        var type = typeof(T);
        object? parser =
            type == typeof(string) ? new LayoutParser<string>(String) :
            type == typeof(bool) ? new LayoutParser<bool>(Bool) :
            type == typeof(int) ? new LayoutParser<int>(Int) :
            type == typeof(float) ? new LayoutParser<float>(Float) :
            type == typeof(decimal) ? new LayoutParser<decimal>(Decimal) :
            type == typeof(Vector2) ? new LayoutParser<Vector2>(Vector2) :
            type == typeof(Color) ? new LayoutParser<Color>(Color) :
            type == typeof(List<string>) ? new LayoutParser<List<string>>(StringList) :
            type == typeof(List<decimal>) ? new LayoutParser<List<decimal>>(DecimalList) :
            type.IsEnum ? new LayoutParser<T>(Enum) :
            null;

        return (LayoutParser<T>?)parser;
    }

    /// <summary>
    /// Attribute text that the matching parser reads back as the same value
    /// </summary>
    public static string Format(object? value) => value switch
    {
        null => "",
        bool b => b ? "true" : "false",
        float f => f.ToString("R", Invariant),
        Vector2 v => $"{v.X.ToString("R", Invariant)},{v.Y.ToString("R", Invariant)}",
        Color { IsNamedColor: true } c => c.Name,
        List<string> items => string.Join("; ", items),
        List<decimal> numbers => string.Join("; ", numbers.Select(x => x.ToString(Invariant))),
        Color c => c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}",
        IFormattable x => x.ToString(null, Invariant),
        _ => value.ToString() ?? ""
    };

    public static bool String(string text, out string value)
    {
        value = text;
        return true;
    }

    /// <summary>
    /// "Uno; Dos; Tres", trimmed, empty items dropped
    /// </summary>
    // shortcut: an item can't contain ';', add an escape if real item lists need one
    public static bool StringList(string text, out List<string> value)
    {
        value = text.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        return true;
    }

    /// <summary>
    /// "120; 80.5", invariant numbers
    /// </summary>
    public static bool DecimalList(string text, out List<decimal> value)
    {
        value = [];
        foreach (var part in text.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            if (!Decimal(part, out var number))
                return false;
            value.Add(number);
        }

        return true;
    }

    /// <summary>
    /// Whether an attribute value is a <c>{Binding ...}</c> or <c>{Loc ...}</c>, which the generator compiles and the loader keeps as text
    /// </summary>
    public static bool IsBinding(string text) => text.TrimStart() is var start && (start.StartsWith("{Binding", StringComparison.Ordinal) || start.StartsWith("{Loc", StringComparison.Ordinal));

    public static bool Bool(string text, out bool value) => bool.TryParse(text.Trim(), out value);

    public static bool Int(string text, out int value) => int.TryParse(text.Trim(), NumberStyles.Integer, Invariant, out value);

    public static bool Float(string text, out float value) => float.TryParse(text.Trim(), NumberStyles.Float, Invariant, out value);

    public static bool Decimal(string text, out decimal value) => decimal.TryParse(text.Trim(), NumberStyles.Number, Invariant, out value);

    /// <summary>
    /// "x,y"
    /// </summary>
    public static bool Vector2(string text, out Vector2 value)
    {
        var parts = text.Split(',');
        if (parts.Length == 2 && Float(parts[0], out var x) && Float(parts[1], out var y))
        {
            value = new Vector2(x, y);
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// #RRGGBB, #AARRGGBB or a color name
    /// </summary>
    public static bool Color(string text, out Color value)
    {
        text = text.Trim();
        if (text.StartsWith('#') && text.Length is 7 or 9
            && uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, Invariant, out var hex))
        {
            value = System.Drawing.Color.FromArgb((int)(text.Length == 7 ? 0xFF000000 | hex : hex));
            return true;
        }

        // the generator only knows the static Color properties, which excludes system colors
        value = System.Drawing.Color.FromName(text);
        return value.IsKnownColor && !value.IsSystemColor;
    }

    /// <summary>
    /// Member names, case-insensitive, flags joined with ',' or '|'
    /// </summary>
    public static bool Enum<T>(string text, out T value)
    {
        var names = System.Enum.GetNames(typeof(T));
        var parts = new List<string>();

        foreach (var part in text.Split([',', '|'], StringSplitOptions.RemoveEmptyEntries))
        {
            // exact names only: Enum.Parse alone would also take numbers
            var name = Array.Find(names, x => string.Equals(x, part.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                value = default!;
                return false;
            }

            parts.Add(name);
        }

        value = parts.Count > 0 ? (T)System.Enum.Parse(typeof(T), string.Join(',', parts)) : default!;
        return parts.Count > 0;
    }
}
