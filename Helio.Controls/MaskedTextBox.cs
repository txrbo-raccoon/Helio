using System.Text;

namespace Helio.Controls;

/// <summary>
/// Text box limited by a mask, as in WinForms: 0 digit, 9 optional digit, L letter, ? optional letter, A letter or digit,
/// a optional letter or digit, &amp; any character, \ escapes the next character; anything else is a literal the box inserts
/// itself. Characters that don't fit their position are dropped. Examples: "00000" (postal code), "00000000L" (NIF), "000 00 00 00".
/// </summary>
// shortcut: no WinForms case markers (&gt; &lt;) or prompt characters inside the text; add them if forms need fixed-position editing
public class MaskedTextBox : TextBox
{
    private readonly record struct Slot(char Kind, char Literal)
    {
        public bool IsLiteral => Kind == '\0';
        public bool IsRequired => Kind is '0' or 'L' or 'A' or '&';

        public bool Accepts(char c) => Kind switch
        {
            '0' or '9' => char.IsAsciiDigit(c),
            'L' or '?' => char.IsLetter(c),
            'A' or 'a' => char.IsLetterOrDigit(c),
            '&' => !char.IsControl(c),
            _ => false
        };
    }

    private string _mask = "";
    private List<Slot> _slots = [];

    public string Mask
    {
        get => _mask;
        set
        {
            _mask = value;
            _slots = ParseMask(value);
            Text = Text;
        }
    }

    /// <summary>
    /// The typed characters without the mask's literals
    /// </summary>
    public string RawText => Strip(Text);

    /// <summary>
    /// Whether every required position is filled
    /// </summary>
    public bool IsMaskCompleted
    {
        get
        {
            var filled = Apply(RawText).Filled;
            return !_slots.Where((slot, i) => slot.IsRequired && !filled[i]).Any();
        }
    }

    /// <summary>
    /// Partly filled while not being edited; empty counts as valid, so required fields need their own check
    /// </summary>
    public override bool HasInputError => !IsFocused && Text.Length > 0 && !IsMaskCompleted;

    // the mask with '_' for every position, e.g. "___ __ __ __"
    protected override string Placeholder =>
        PlaceholderText.Length > 0 ? PlaceholderText : new string(_slots.Select(x => x.IsLiteral ? x.Literal : '_').ToArray());

    private static List<Slot> ParseMask(string mask)
    {
        var slots = new List<Slot>();
        for (int i = 0; i < mask.Length; i++)
        {
            char c = mask[i];
            if (c == '\\' && i + 1 < mask.Length)
                slots.Add(new Slot('\0', mask[++i]));
            else if (c is '0' or '9' or 'L' or '?' or 'A' or 'a' or '&')
                slots.Add(new Slot(c, '\0'));
            else
                slots.Add(new Slot('\0', c));
        }

        return slots;
    }

    // typed characters are everything that isn't one of the mask's literals
    private string Strip(string text)
    {
        var literals = _slots.Where(x => x.IsLiteral).Select(x => x.Literal).ToHashSet();
        return string.Concat(text.Where(c => !literals.Contains(c)));
    }

    /// <summary>
    /// Lays raw characters into the mask. Literals are only written before a following character, so the text never ends in one.
    /// Returns the text, which slots got a character, and for each raw character used, the text length right after it.
    /// </summary>
    private (string Text, List<bool> Filled, List<int> Ends) Apply(string raw)
    {
        var text = new StringBuilder();
        var filled = new List<bool>();
        var ends = new List<int>();
        var pendingLiterals = new StringBuilder();
        int next = 0;

        foreach (var slot in _slots)
        {
            if (slot.IsLiteral)
            {
                pendingLiterals.Append(slot.Literal);
                filled.Add(false);
                continue;
            }

            // skip characters this position can't take
            while (next < raw.Length && !slot.Accepts(raw[next]))
            {
                ends.Add(-1);
                next++;
            }

            if (next >= raw.Length)
            {
                filled.Add(false);
                continue;
            }

            text.Append(pendingLiterals).Append(raw[next++]);
            pendingLiterals.Clear();
            filled.Add(true);
            ends.Add(text.Length);
        }

        return (text.ToString(), filled, ends);
    }

    protected override (string Text, int Caret) CoerceText(string text, int caret)
    {
        if (_slots.Count == 0)
            return (text, caret);

        int rawBefore = Strip(text[..Math.Min(caret, text.Length)]).Length;
        var (result, _, ends) = Apply(Strip(text));

        // after the last raw character before the caret that made it into the text
        int position = 0;
        for (int i = 0; i < Math.Min(rawBefore, ends.Count); i++)
        {
            if (ends[i] >= 0)
                position = ends[i];
        }

        return (result, position);
    }
}
