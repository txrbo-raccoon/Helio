using System.Text;

namespace Helio.Controls.Styling;

/// <summary>
/// Thrown by <see cref="Stylesheet.Parse"/> with the 1-based line of the error
/// </summary>
public sealed class StylesheetException(string message, int line) : Exception($"({line}): {message}")
{
    public int Line => line;
}

/// <summary>
/// A CSS subset that styles controls, applied by every <see cref="Window"/> on top of <see cref="Default"/>.
/// Selectors: <c>Type</c> (also matches subclasses), <c>*</c>, <c>#id</c>, <c>.class</c>, <c>:hover</c>, <c>:pressed</c>,
/// <c>:focused</c>, <c>:disabled</c> and any pseudo-class a control adds, combined with descendant spaces and commas.
/// Properties are kebab-case control properties (<c>background-color</c>), <c>color</c> meaning <c>TextColor</c>.
/// Values use the layout format. <c>:root</c> holds <c>--variables</c> read with <c>var(--name, fallback)</c>,
/// <c>@media (prefers-color-scheme: dark|light)</c> limits rules to one scheme and <c>@media (pointer: coarse|fine)</c>
/// to touch or mouse windows (<see cref="Window.TouchMode"/>).
/// </summary>
// shortcut: no child/sibling combinators, attribute selectors, !important or inherited properties; add them when stylesheets need them
public sealed class Stylesheet
{
    internal List<StyleRule> Rules { get; } = [];

    private readonly string _text;
    private int _pos;

    private Stylesheet(string text) => _text = text;

    /// <summary>
    /// The built-in light and dark theme. Its variables (<c>--background</c>, <c>--text</c>, <c>--accent</c>...) can be overridden in a later <c>:root</c>.
    /// </summary>
    public static Stylesheet Default { get; } = Parse(DefaultTheme.Css);

    /// <exception cref="StylesheetException">On the first syntax error</exception>
    public static Stylesheet Parse(string css)
    {
        var sheet = new Stylesheet(css);
        sheet.ParseRules(media: null);

        if (sheet._pos < css.Length)
            throw sheet.Error("Unexpected '}'");

        return sheet;
    }

    private void ParseRules(string? media)
    {
        while (true)
        {
            SkipWhitespaceAndComments();
            if (_pos >= _text.Length || _text[_pos] == '}')
                return;

            int start = _pos;
            var prelude = StripComments(ReadUntil('{')).Trim();
            _pos++;

            if (prelude.StartsWith('@'))
            {
                if (media is not null)
                    throw Error("@media can't be nested", start);

                ParseRules(ParseMedia(prelude, start));
                Expect('}');
                continue;
            }

            var declarations = ParseDeclarations();
            foreach (var selector in prelude.Split(','))
                Rules.Add(new StyleRule(ParseSelector(selector.Trim(), start), declarations, media));
        }
    }

    // the feature without spaces, such as "prefers-color-scheme:dark"
    private string ParseMedia(string prelude, int start)
    {
        var normalized = new string(prelude.Where(c => !char.IsWhiteSpace(c)).ToArray());
        return normalized switch
        {
            "@media(prefers-color-scheme:dark)" or "@media(prefers-color-scheme:light)" or "@media(pointer:coarse)" or "@media(pointer:fine)" => normalized[7..^1],
            _ => throw Error($"Unsupported at-rule '{prelude}', only @media (prefers-color-scheme: dark|light) and (pointer: coarse|fine)", start)
        };
    }

    private List<(string Property, string Value)> ParseDeclarations()
    {
        var declarations = new List<(string, string)>();
        int start = _pos;
        var block = ReadUntil('}');
        _pos++;

        foreach (var declaration in StripComments(block).Split(';'))
        {
            if (string.IsNullOrWhiteSpace(declaration))
                continue;

            int colon = declaration.IndexOf(':');
            if (colon <= 0)
                throw Error($"Expected 'property: value' in '{declaration.Trim()}'", start);

            var name = declaration[..colon].Trim();
            var value = declaration[(colon + 1)..].Trim();
            if (value.Length == 0)
                throw Error($"Missing value for '{name}'", start);

            declarations.Add((ToPropertyName(name), value));
        }

        return declarations;
    }

    /// <summary>
    /// background-color → BackgroundColor, color → TextColor, --variables unchanged
    /// </summary>
    private static string ToPropertyName(string name)
    {
        if (name.StartsWith("--", StringComparison.Ordinal))
            return name;

        if (name == "color")
            return "TextColor";

        var result = new StringBuilder();
        foreach (var part in name.Split('-', StringSplitOptions.RemoveEmptyEntries))
            result.Append(char.ToUpperInvariant(part[0])).Append(part, 1, part.Length - 1);

        return result.ToString();
    }

    private Selector ParseSelector(string text, int start)
    {
        if (text == ":root")
            return Selector.Root;

        if (text.Length == 0)
            throw Error("Empty selector", start);

        var parts = new List<Compound>();
        foreach (var part in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            parts.Add(ParseCompound(part, start));

        return new Selector(parts);
    }

    private Compound ParseCompound(string text, int start)
    {
        string? type = null, id = null;
        var classes = new List<string>();
        var pseudoClasses = new List<string>();
        int i = 0;

        if (text[0] == '*')
            i = 1;
        else if (IsIdentChar(text[0]))
            type = ReadIdent(text, ref i);

        while (i < text.Length)
        {
            char prefix = text[i++];
            var ident = ReadIdent(text, ref i);
            if (ident.Length == 0)
                throw Error($"Invalid selector '{text}'", start);

            switch (prefix)
            {
                case '#': id = ident; break;
                case '.': classes.Add(ident); break;
                case ':': pseudoClasses.Add(ident); break;
                default: throw Error($"Unsupported selector '{text}', only Type, *, #id, .class, :pseudo and descendant spaces", start);
            }
        }

        return new Compound(type, id, classes, pseudoClasses);
    }

    private static bool IsIdentChar(char c) => char.IsLetterOrDigit(c) || c is '-' or '_';

    private static string ReadIdent(string text, ref int i)
    {
        int start = i;
        while (i < text.Length && IsIdentChar(text[i]))
            i++;

        return text[start..i];
    }

    private string ReadUntil(char end)
    {
        int start = _pos;
        int index = _text.IndexOf(end, _pos);
        if (index < 0)
            throw Error($"Missing '{end}'", start);

        _pos = index;
        return _text[start..index];
    }

    private void Expect(char c)
    {
        SkipWhitespaceAndComments();
        if (_pos >= _text.Length || _text[_pos] != c)
            throw Error($"Expected '{c}'");

        _pos++;
    }

    private void SkipWhitespaceAndComments()
    {
        while (_pos < _text.Length)
        {
            if (char.IsWhiteSpace(_text[_pos]))
            {
                _pos++;
            }
            else if (string.CompareOrdinal(_text, _pos, "/*", 0, 2) == 0)
            {
                int end = _text.IndexOf("*/", _pos + 2, StringComparison.Ordinal);
                if (end < 0)
                    throw Error("Unclosed comment");

                _pos = end + 2;
            }
            else
            {
                return;
            }
        }
    }

    private static string StripComments(string text)
    {
        int start;
        while ((start = text.IndexOf("/*", StringComparison.Ordinal)) >= 0)
        {
            int end = text.IndexOf("*/", start + 2, StringComparison.Ordinal);
            text = end < 0 ? text[..start] : text[..start] + text[(end + 2)..];
        }

        return text;
    }

    private StylesheetException Error(string message, int? at = null)
    {
        int pos = Math.Min(at ?? _pos, _text.Length);
        int line = 1;
        for (int i = 0; i < pos; i++)
        {
            if (_text[i] == '\n')
                line++;
        }

        return new StylesheetException(message, line);
    }
}

/// <param name="Media">null for every window, else the feature it needs, such as "pointer:coarse"</param>
internal sealed record StyleRule(Selector Selector, List<(string Property, string Value)> Declarations, string? Media);

internal sealed record Compound(string? Type, string? Id, List<string> Classes, List<string> PseudoClasses)
{
    public bool Matches(Control control)
    {
        if (Id is not null && control.Id != Id)
            return false;

        if (Type is not null && !IsOfType(control, Type))
            return false;

        if (Classes.Count > 0)
        {
            var own = control.StyleClass.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (!Classes.All(own.Contains))
                return false;
        }

        return PseudoClasses.All(control.HasPseudoClass);
    }

    private static bool IsOfType(Control control, string name)
    {
        for (var type = control.GetType(); type is not null; type = type.BaseType)
        {
            if (type.Name == name)
                return true;
        }

        return false;
    }
}

internal sealed class Selector(List<Compound> parts)
{
    public static readonly Selector Root = new([]);

    public bool IsRoot => this == Root;

    public IEnumerable<string> PseudoClasses => parts.SelectMany(part => part.PseudoClasses);

    /// <summary>
    /// (ids, classes and pseudo-classes, types) packed so a larger number wins
    /// </summary>
    public int Specificity { get; } =
        parts.Sum(p => (p.Id is null ? 0 : 1_000_000) + 1_000 * (p.Classes.Count + p.PseudoClasses.Count) + (p.Type is null ? 0 : 1));

    public bool Matches(Control control)
    {
        if (parts.Count == 0 || !parts[^1].Matches(control))
            return false;

        // every earlier part must match some ancestor, in order
        Control? ancestor = control.Parent;
        for (int i = parts.Count - 2; i >= 0; i--)
        {
            while (ancestor is not null && !parts[i].Matches(ancestor))
                ancestor = ancestor.Parent;

            if (ancestor is null)
                return false;

            ancestor = ancestor.Parent;
        }

        return true;
    }
}
