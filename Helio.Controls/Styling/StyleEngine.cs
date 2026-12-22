using System.Collections.Concurrent;
using Helio.Controls.Layout;

namespace Helio.Controls.Styling;

/// <summary>
/// Resolves stylesheets into each control's <see cref="Control.StyleValues"/>. Matching depends only on a control's type, id,
/// classes and pseudo-class states and on those of its ancestors, so results are cached by that signature and shared.
/// </summary>
internal sealed class StyleEngine
{
    private const int MaxVariableDepth = 16;
    // dynamic ids or classes could grow the cache forever; it starts over past this
    private const int MaxSignatures = 10_000;

    private readonly List<StyleRule> _rules = [];
    private readonly Dictionary<string, string> _variables = new(StringComparer.Ordinal);
    private readonly List<(int Specificity, int Order, StyleRule Rule)> _matches = [];

    // pseudo-classes any rule tests, in a fixed order: a control's state is a bit mask over them
    private readonly List<string> _pseudoClasses;
    private readonly Dictionary<Signature, (int Id, IReadOnlyDictionary<string, string> Values)> _cache = [];

    private readonly record struct Signature(Type Type, string? Id, string StyleClass, ulong States, int Parent);

    /// <param name="media">Features the window has, such as "prefers-color-scheme:dark" and "pointer:coarse"</param>
    public StyleEngine(IEnumerable<Stylesheet> sheets, IReadOnlySet<string> media)
    {
        foreach (var rule in sheets.SelectMany(sheet => sheet.Rules))
        {
            if (rule.Media is { } feature && !media.Contains(feature))
                continue;

            if (!rule.Selector.IsRoot)
            {
                _rules.Add(rule);
                continue;
            }

            foreach (var (name, value) in rule.Declarations)
            {
                if (name.StartsWith("--", StringComparison.Ordinal))
                    _variables[name] = value;
            }
        }

        _pseudoClasses = _rules.SelectMany(rule => rule.Selector.PseudoClasses).Distinct().ToList();
    }

    /// <summary>
    /// Styles the control and everything below it
    /// </summary>
    public void Apply(Control control)
    {
        if (_cache.Count > MaxSignatures)
            _cache.Clear();

        Apply(control, control.Parent is { } parent ? Lookup(parent, Ancestors(parent)).Id : -1);
    }

    // signature id of a control's parent chain, for a subtree styled on its own (a popup)
    private int Ancestors(Control control) => control.Parent is { } parent ? Lookup(parent, Ancestors(parent)).Id : -1;

    private void Apply(Control control, int parent)
    {
        var (id, values) = Lookup(control, parent);
        control.StyleValues = values;

        if (control is Panel panel)
        {
            foreach (var child in panel.Children)
                Apply(child, id);
        }
    }

    private (int Id, IReadOnlyDictionary<string, string> Values) Lookup(Control control, int parent)
    {
        // more pseudo-classes than mask bits: no sharing, every control matches on its own
        if (_pseudoClasses.Count > 64)
            return (-1, Match(control));

        ulong states = 0;
        for (int i = 0; i < _pseudoClasses.Count; i++)
        {
            if (control.HasPseudoClass(_pseudoClasses[i]))
                states |= 1UL << i;
        }

        var signature = new Signature(control.GetType(), control.Id, control.StyleClass, states, parent);
        if (!_cache.TryGetValue(signature, out var entry))
        {
            entry = (_cache.Count, Match(control));
            _cache[signature] = entry;
        }

        return entry;
    }

    private Dictionary<string, string> Match(Control control)
    {
        _matches.Clear();
        for (int i = 0; i < _rules.Count; i++)
        {
            if (_rules[i].Selector.Matches(control))
                _matches.Add((_rules[i].Selector.Specificity, i, _rules[i]));
        }

        // later wins: lower specificity first, source order breaks ties
        _matches.Sort((a, b) => a.Specificity != b.Specificity ? a.Specificity.CompareTo(b.Specificity) : a.Order.CompareTo(b.Order));

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (_, _, rule) in _matches)
        {
            foreach (var (property, value) in rule.Declarations)
            {
                if (Resolve(value, 0) is { } resolved)
                    values[property] = resolved;
            }
        }

        return values;
    }

    // var(--name) or var(--name, fallback); null when it can't be resolved
    private string? Resolve(string value, int depth)
    {
        if (!value.StartsWith("var(", StringComparison.Ordinal) || !value.EndsWith(')') || depth > MaxVariableDepth)
            return value;

        var inner = value[4..^1];
        int comma = inner.IndexOf(',');
        var name = (comma < 0 ? inner : inner[..comma]).Trim();

        if (_variables.TryGetValue(name, out var variable))
            return Resolve(variable, depth + 1);

        return comma < 0 ? null : Resolve(inner[(comma + 1)..].Trim(), depth + 1);
    }
}

/// <summary>
/// One parser per value type, shared by every <see cref="Control.Styled{T}"/> call
/// </summary>
internal static class StyleParser<T>
{
    public static readonly LayoutParser<T>? Parse = LayoutValues.ParserFor<T>();

    // style values are a few distinct strings read every frame; concurrent because tests style windows in parallel
    private static readonly ConcurrentDictionary<string, (bool Ok, T Value)> Parsed = new(StringComparer.Ordinal);

    public static bool TryParse(string raw, out T value)
    {
        var (ok, parsed) = Parsed.GetOrAdd(raw, static text => Parse is { } parse && parse(text, out var v) ? (true, v) : (false, default!));
        value = parsed;
        return ok;
    }
}
