using System.Globalization;
using System.Runtime.CompilerServices;

namespace Helio.Controls;

/// <summary>
/// Translated strings for layouts (<c>Text="{Loc Key}"</c>) and code (<see cref="Get"/>). A lookup tries <see cref="Culture"/>
/// (es-ES), then its parents (es), then the invariant table (culture ""), and finally returns the key itself.
/// Use it from the runtime thread.
/// </summary>
public static class Localization
{
    private static readonly Dictionary<string, Dictionary<string, string>> Tables = new(StringComparer.OrdinalIgnoreCase);
    // texts set from {Loc}, run again when the culture changes; weak, so closed windows go away
    private static readonly ConditionalWeakTable<object, List<Action>> Updates = [];
    private static readonly Lock Gate = new();

    private static CultureInfo _culture = CultureInfo.CurrentUICulture;

    /// <summary>
    /// Language of <see cref="Get"/>. Setting it also makes it the calling thread's culture, so number and date formats
    /// follow, and rewrites every text a layout took from <c>{Loc}</c>.
    /// </summary>
    public static CultureInfo Culture
    {
        get => _culture;
        set
        {
            _culture = value;
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = value;

            List<Action> updates;
            lock (Gate)
                updates = Updates.SelectMany(entry => entry.Value).ToList();
            foreach (var update in updates)
                update();

            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Raised after <see cref="Culture"/> changes, for texts built in code; unsubscribe when they go away
    /// </summary>
    public static event Action? Changed;

    public static void Add(string culture, string key, string value)
    {
        lock (Gate)
        {
            if (!Tables.TryGetValue(culture, out var table))
                Tables[culture] = table = new Dictionary<string, string>(StringComparer.Ordinal);
            table[key] = value;
        }
    }

    public static void Add(string culture, IEnumerable<KeyValuePair<string, string>> strings)
    {
        foreach (var (key, value) in strings)
            Add(culture, key, value);
    }

    /// <summary>
    /// Reads "Key = value" lines (UTF-8) into the culture's table. Lines starting with '#' and blank lines are skipped,
    /// and "\n" in a value is a line break. Relative paths go through <see cref="Assets.BaseDirectory"/>.
    /// </summary>
    public static void Load(string culture, string path)
    {
        foreach (var line in File.ReadLines(Assets.Resolve(path)))
        {
            var text = line.Trim();
            int equals = text.IndexOf('=');
            if (text.Length == 0 || text.StartsWith('#') || equals <= 0)
                continue;

            Add(culture, text[..equals].Trim(), text[(equals + 1)..].Trim().Replace("\\n", "\n"));
        }
    }

    public static string Get(string key)
    {
        lock (Gate)
        {
            for (var culture = _culture; ; culture = culture.Parent)
            {
                if (Tables.TryGetValue(culture.Name, out var table) && table.TryGetValue(key, out var value))
                    return value;

                if (culture.Equals(CultureInfo.InvariantCulture))
                    return key;
            }
        }
    }

    /// <summary>
    /// Runs the update now and again whenever <see cref="Culture"/> changes, as long as the owner is alive.
    /// Generated layout code uses it for <c>{Loc}</c>.
    /// </summary>
    public static void Track(object owner, Action update)
    {
        lock (Gate)
            Updates.GetOrCreateValue(owner).Add(update);
        update();
    }

    /// <summary>
    /// The key of a <c>{Loc Key}</c> attribute value, or null when the value isn't one
    /// </summary>
    public static string? KeyOf(string text)
    {
        text = text.Trim();
        return text.StartsWith("{Loc ", StringComparison.Ordinal) && text.EndsWith('}') && text[5..^1].Trim() is { Length: > 0 } key ? key : null;
    }
}
