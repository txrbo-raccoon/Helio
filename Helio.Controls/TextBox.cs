using System.Drawing;
using System.Globalization;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public class TextBox : Control
{
    protected internal override bool TakesTextInput => !ReadOnly;

    // multiline boxes scroll under the finger; single-line ones drag-select
    protected internal override bool? PansOnTouch => Multiline;

    /// <summary>
    /// Keyboard a window in <see cref="Window.TouchMode"/> shows while this box has focus
    /// </summary>
    public KeyboardKind KeyboardKind { get; set; }

    protected override bool IsTabStopByDefault => true;

    private const float Padding = 4;
    private const int WheelLines = 3;

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }
    private Color? _selectionColor;
    public Color SelectionColor { get => _selectionColor ?? Styled(nameof(SelectionColor), Color.Empty); set => _selectionColor = value; }
    private Color? _placeholderColor;
    public Color PlaceholderColor { get => _placeholderColor ?? Styled(nameof(PlaceholderColor), Color.Empty); set => _placeholderColor = value; }

    /// <summary>
    /// Enter inserts a line break, Up/Down move between lines and the wheel scrolls vertically
    /// </summary>
    public bool Multiline { get; set; }

    protected internal override bool AcceptsEnter => Multiline;

    /// <summary>
    /// Wraps long lines at spaces when <see cref="Multiline"/>; otherwise lines scroll horizontally
    /// </summary>
    public bool WordWrap { get; set; } = true;

    /// <summary>
    /// Blocks editing; the text can still be selected and copied
    /// </summary>
    public bool ReadOnly { get; set; }

    /// <summary>
    /// Maximum length typed or pasted, 0 for none. Setting <see cref="Text"/> in code isn't limited.
    /// </summary>
    public int MaxLength { get; set; }

    /// <summary>
    /// Shown while the text is empty
    /// </summary>
    public string PlaceholderText { get; set; } = "";

    private string _text = "";
    private int _caret;
    // the other end of the selection; equal to the caret when nothing is selected
    private int _anchor;
    private float _scrollX;
    private float _scrollY;
    private bool _scrollToCaret;
    private bool _selecting;
    private float _lineHeight;
    private float _contentHeight;
    // input handlers need text widths outside a frame
    private ITextMeasurer? _measurer;

    public string Text
    {
        get => _text;
        set => SetText(CoerceText(value, Math.Min(_caret, value.Length)).Text);
    }

    private void SetText(string value)
    {
        if (_text == value)
            return;

        _text = value;
        _caret = Math.Min(_caret, value.Length);
        _anchor = Math.Min(_anchor, value.Length);
        _scrollToCaret = true;
        TextChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Adjusts text about to be set or typed, such as applying a mask; returns where the caret goes in the result
    /// </summary>
    protected virtual (string Text, int Caret) CoerceText(string text, int caret) => (text, caret);

    /// <summary>
    /// Room kept free on the right for buttons a subclass draws, such as spin or dropdown buttons
    /// </summary>
    protected virtual float ButtonsWidth => 0;

    // the text cursor over the text, the arrow over the buttons subclasses draw on the right
    protected internal override CursorShape CursorAt(Vector2 point) =>
        point.X >= AbsolutePosition.X + Size.X - ButtonsWidth ? CursorShape.Arrow : CursorShape.IBeam;

    /// <summary>
    /// Shown while the text is empty; <see cref="PlaceholderText"/> unless a subclass has its own
    /// </summary>
    protected virtual string Placeholder => PlaceholderText;

    public event EventHandler? TextChanged;

    public int SelectionStart => Math.Min(_caret, _anchor);
    public int SelectionLength => Math.Abs(_caret - _anchor);
    public string SelectedText => _text.Substring(SelectionStart, SelectionLength);

    /// <summary>
    /// Selects a range; the caret goes to its end
    /// </summary>
    public void Select(int start, int length)
    {
        _anchor = Math.Clamp(start, 0, _text.Length);
        MoveCaret(Math.Clamp(start + length, 0, _text.Length), true);
    }

    public void SelectAll() => Select(0, _text.Length);

    public void Copy()
    {
        if (SelectionLength > 0 && Root is Window window)
            window.Clipboard.Text = SelectedText;
    }

    public void Cut()
    {
        if (ReadOnly)
            return;

        Copy();
        Insert("");
    }

    public void Paste()
    {
        if (Root is Window window)
            Insert(window.Clipboard.Text);
    }

    /// <summary>
    /// Replaces the selection, as typing does. Single-line boxes keep only the first line.
    /// </summary>
    private void Insert(string text)
    {
        if (ReadOnly)
            return;

        text = text.ReplaceLineEndings("\n");
        if (!Multiline && text.IndexOf('\n') is >= 0 and var newline)
            text = text[..newline];

        int start = SelectionStart;
        string rest = _text.Remove(start, SelectionLength);
        if (MaxLength > 0)
            text = text[..Math.Min(text.Length, Math.Max(MaxLength - rest.Length, 0))];

        var (result, caret) = CoerceText(rest.Insert(start, text), start + text.Length);
        // a rejected edit (e.g. a letter in a digit-only mask) keeps the selection and caret
        if (result == _text)
            return;

        _caret = _anchor = Math.Min(caret, result.Length);
        SetText(result);
        _scrollToCaret = true;
    }

    private void MoveCaret(int index, bool extend)
    {
        _caret = index;
        if (!extend)
            _anchor = index;
        _scrollToCaret = true;
    }

    protected internal override void OnTextInput(string text) => Insert(text);

    protected internal override void OnKeyDown(Key key)
    {
        var modifiers = (Root as Window)?.Modifiers ?? KeyModifiers.None;
        bool shift = modifiers.HasFlag(KeyModifiers.Shift);
        // AltGr arrives as Ctrl+Alt and types characters such as @ or €
        bool ctrl = modifiers.HasFlag(KeyModifiers.Control) && !modifiers.HasFlag(KeyModifiers.Alt);
        bool collapse = SelectionLength > 0 && !shift;

        switch (key)
        {
            case Key.A when ctrl:
                SelectAll();
                break;
            case Key.C when ctrl:
                Copy();
                break;
            case Key.X when ctrl:
                Cut();
                break;
            case Key.V when ctrl:
                Paste();
                break;
            case Key.Backspace when !ReadOnly:
                if (SelectionLength == 0)
                    _anchor = ctrl ? WordLeft(_caret) : PreviousElement(_caret);
                Insert("");
                break;
            case Key.Delete when !ReadOnly:
                if (SelectionLength == 0)
                    _anchor = ctrl ? WordRight(_caret) : NextElement(_caret);
                Insert("");
                break;
            case Key.Left:
                MoveCaret(collapse ? SelectionStart : ctrl ? WordLeft(_caret) : PreviousElement(_caret), shift);
                break;
            case Key.Right:
                MoveCaret(collapse ? SelectionStart + SelectionLength : ctrl ? WordRight(_caret) : NextElement(_caret), shift);
                break;
            case Key.Home:
                MoveCaret(ctrl || !Multiline ? 0 : CaretLine().Start, shift);
                break;
            case Key.End:
                MoveCaret(ctrl || !Multiline ? _text.Length : CaretLine().End, shift);
                break;
            case Key.Up or Key.Down when Multiline && _measurer is { } measurer:
                var lines = Lines(measurer);
                int line = LineOf(lines, _caret);
                int target = key == Key.Up ? line - 1 : line + 1;
                if (target < 0)
                    MoveCaret(0, shift);
                else if (target >= lines.Count)
                    MoveCaret(_text.Length, shift);
                else
                    MoveCaret(IndexAtX(measurer, lines[target], Width(measurer, lines[line].Start, _caret)), shift);
                break;
            case Key.Enter when Multiline:
                Insert("\n");
                break;
        }
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button != MouseButton.Left || _measurer is null)
            return;

        bool shift = ((Root as Window)?.Modifiers ?? KeyModifiers.None).HasFlag(KeyModifiers.Shift);
        MoveCaret(IndexAtPoint(_measurer, position), shift);
        _selecting = true;
    }

    protected internal override void OnMouseMove(Vector2 position)
    {
        if (_selecting && _measurer is not null)
            MoveCaret(IndexAtPoint(_measurer, position), true);
    }

    protected internal override void OnMouseUp(Vector2 position, MouseButton button) => _selecting = false;

    protected internal override bool OnMouseWheel(Vector2 delta)
    {
        float view = MathF.Max(Size.Y - 2 * Padding, 0);
        if (!Multiline || _contentHeight <= view)
            return false;

        _scrollY = Math.Clamp(_scrollY - delta.Y * _lineHeight * WheelLines, 0, _contentHeight - view);
        return true;
    }

    protected internal override void OnLayout(ITextMeasurer text) => _measurer = text;

    protected internal override void OnDraw(IRenderContext ctx)
    {
        _measurer = ctx;
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, BackgroundColor);
        ctx.DrawRect(pos, Size, BorderColor);

        var lines = Lines(ctx);
        _lineHeight = ctx.MeasureText("", FontSize).Y;
        _contentHeight = lines.Count * _lineHeight;
        float innerX = MathF.Max(Size.X - 2 * Padding - 1 - ButtonsWidth, 0);
        float innerY = Multiline ? MathF.Max(Size.Y - 2 * Padding, 0) : Size.Y;

        int caretLine = LineOf(lines, _caret);
        float caretX = Width(ctx, lines[caretLine].Start, _caret);
        float caretY = caretLine * _lineHeight;
        float widest = lines.Max(x => Width(ctx, x.Start, x.End));

        _scrollX = Math.Clamp(_scrollX, 0, MathF.Max(widest - innerX, 0));
        _scrollY = Math.Clamp(_scrollY, 0, MathF.Max(_contentHeight - innerY, 0));

        // scroll just enough to keep the caret visible, only after it moved so the wheel can scroll away from it
        if (_scrollToCaret)
        {
            _scrollToCaret = false;
            if (caretX - _scrollX > innerX)
                _scrollX = caretX - innerX;
            else if (caretX < _scrollX)
                _scrollX = caretX;

            if (caretY + _lineHeight - _scrollY > innerY)
                _scrollY = caretY + _lineHeight - innerY;
            else if (caretY < _scrollY)
                _scrollY = caretY;
        }

        var origin = TextOrigin(pos);
        ctx.PushClip(pos + new Vector2(Padding, Multiline ? Padding : 0), new Vector2(innerX + 1, innerY));

        if (_text.Length == 0 && Placeholder.Length > 0)
            ctx.DrawText(Placeholder, origin, PlaceholderColor, FontSize);

        for (int i = 0; i < lines.Count; i++)
        {
            var (start, end) = lines[i];
            var lineOrigin = origin + new Vector2(0, i * _lineHeight);
            if (lineOrigin.Y + _lineHeight < pos.Y || lineOrigin.Y > pos.Y + Size.Y)
                continue;

            int from = Math.Max(SelectionStart, start), to = Math.Min(SelectionStart + SelectionLength, end);
            if (IsFocused && from < to)
            {
                float x = Width(ctx, start, from);
                ctx.FillRect(lineOrigin + new Vector2(x, 0), new Vector2(Width(ctx, start, to) - x, _lineHeight), SelectionColor);
            }

            if (end > start)
                ctx.DrawText(_text[start..end], lineOrigin, TextColor, FontSize);
        }

        if (IsFocused)
            ctx.FillRect(origin + new Vector2(caretX, caretY), new Vector2(1, _lineHeight), TextColor);

        ctx.PopClip();
    }

    // top-left of the first line, after scrolling; single-line text is centered vertically
    private Vector2 TextOrigin(Vector2 pos) =>
        pos + new Vector2(Padding - _scrollX, (Multiline ? Padding : (Size.Y - _lineHeight) / 2) - _scrollY);

    private int IndexAtPoint(ITextMeasurer measurer, Vector2 point)
    {
        var lines = Lines(measurer);
        _lineHeight = measurer.MeasureText("", FontSize).Y;
        var local = point - TextOrigin(AbsolutePosition);
        int line = Math.Clamp((int)MathF.Floor(local.Y / MathF.Max(_lineHeight, 1)), 0, lines.Count - 1);
        return IndexAtX(measurer, lines[line], local.X);
    }

    // the text element boundary on the line nearest to x
    private int IndexAtX(ITextMeasurer measurer, (int Start, int End) line, float x)
    {
        int best = line.Start;
        float bestDistance = MathF.Abs(x);
        for (int i = line.Start; i < line.End;)
        {
            i += StringInfo.GetNextTextElementLength(_text, i);
            float distance = MathF.Abs(Width(measurer, line.Start, i) - x);
            // widths only grow along the line
            if (distance >= bestDistance)
                break;

            best = i;
            bestDistance = distance;
        }

        return best;
    }

    private (int Start, int End) CaretLine() =>
        _measurer is { } measurer && Lines(measurer) is var lines ? lines[LineOf(lines, _caret)] : (0, _text.Length);

    private static int LineOf(List<(int Start, int End)> lines, int index) => Math.Max(lines.FindLastIndex(x => x.Start <= index), 0);

    private float Width(ITextMeasurer measurer, int start, int end) => measurer.MeasureText(_text[start..end], FontSize).X;

    /// <summary>
    /// Visual lines as [Start, End) ranges, never empty. Line breaks are excluded; wrapped lines keep their trailing space.
    /// </summary>
    // shortcut: lines are re-measured on every frame and wrap measures each prefix, quadratic in line length; cache per text and width if long texts get slow
    private List<(int Start, int End)> Lines(ITextMeasurer measurer)
    {
        if (!Multiline)
            return [(0, _text.Length)];

        var lines = new List<(int, int)>();
        float inner = MathF.Max(Size.X - 2 * Padding - 1 - ButtonsWidth, 0);
        int paragraph = 0;
        while (true)
        {
            int end = _text.IndexOf('\n', paragraph);
            if (end < 0)
                end = _text.Length;

            int start = paragraph;
            while (WordWrap && start < end && Width(measurer, start, end) > inner)
            {
                // the longest prefix that fits, at least one text element
                int fit = start + StringInfo.GetNextTextElementLength(_text, start);
                for (int i = fit; i < end;)
                {
                    i += StringInfo.GetNextTextElementLength(_text, i);
                    if (Width(measurer, start, i) > inner)
                        break;
                    fit = i;
                }

                int space = _text.LastIndexOf(' ', fit - 1, fit - start);
                int split = space > start ? space + 1 : fit;
                // a single element wider than the box
                if (split >= end)
                    break;

                lines.Add((start, split));
                start = split;
            }

            lines.Add((start, end));
            if (end == _text.Length)
                return lines;

            paragraph = end + 1;
        }
    }

    private int NextElement(int index) => index >= _text.Length ? index : index + StringInfo.GetNextTextElementLength(_text, index);

    private int PreviousElement(int index)
    {
        int previous = 0;
        for (int i = 0; i < index; i += StringInfo.GetNextTextElementLength(_text, i))
            previous = i;
        return previous;
    }

    private int WordLeft(int index)
    {
        while (index > 0 && char.IsWhiteSpace(_text[index - 1]))
            index--;
        while (index > 0 && !char.IsWhiteSpace(_text[index - 1]))
            index--;
        return index;
    }

    private int WordRight(int index)
    {
        while (index < _text.Length && !char.IsWhiteSpace(_text[index]))
            index++;
        while (index < _text.Length && char.IsWhiteSpace(_text[index]))
            index++;
        return index;
    }
}
