using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Shows the selected item; pressing it drops down a list to pick from
/// </summary>
public class ComboBox : Control
{
    protected override bool IsTabStopByDefault => true;
    protected internal override bool AcceptsEnter => true;

    private const float Padding = 4;
    private const float ArrowSpace = 18;

    public List<string> Items { get; } = [];

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    public int MaxDropDownItems { get; set; } = 8;
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    private readonly DropDownList _list;
    private int _selectedIndex = -1;

    public ComboBox()
    {
        _list = new DropDownList(this);
    }

    /// <summary>
    /// -1 when nothing is selected or the selected item was removed
    /// </summary>
    public int SelectedIndex
    {
        get => _selectedIndex < Items.Count ? _selectedIndex : -1;
        set
        {
            value = value >= 0 && value < Items.Count ? value : -1;
            if (value == _selectedIndex)
                return;

            _selectedIndex = value;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Setting an item not in <see cref="Items"/> (or null) clears the selection; set Items first
    /// </summary>
    public string? SelectedItem
    {
        get => SelectedIndex >= 0 ? Items[SelectedIndex] : null;
        set => SelectedIndex = value is null ? -1 : Items.IndexOf(value);
    }

    public bool IsDroppedDown { get; private set; }

    public event EventHandler? SelectionChanged;

    public void Open()
    {
        if (IsDroppedDown || Items.Count == 0 || Root is not Window window)
            return;

        _list.Items.Clear();
        _list.Items.AddRange(Items);
        _list.FontSize = FontSize;
        _list.SelectedIndex = SelectedIndex;
        _list.Size = new Vector2(Size.X, Math.Min(Items.Count, MaxDropDownItems) * _list.RowHeight);

        IsDroppedDown = true;
        window.ShowPopup(_list, AbsolutePosition + new Vector2(0, Size.Y), owner: this, closed: () =>
        {
            IsDroppedDown = false;
            window.Focus(this);
        });
        _list.ShowSelected();
        window.Focus(_list);
    }

    public void Close()
    {
        if (IsDroppedDown && Root is Window window)
            window.ClosePopup(_list);
    }

    private void Pick(int index)
    {
        SelectedIndex = index;
        Close();
    }

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button != MouseButton.Left)
            return;

        if (IsDroppedDown)
            Close();
        else
            Open();
    }

    protected internal override void OnKeyDown(Key key)
    {
        switch (key)
        {
            case Key.Enter:
                Open();
                break;
            case Key.Up when SelectedIndex > 0:
                SelectedIndex--;
                break;
            case Key.Down when SelectedIndex < Items.Count - 1:
                SelectedIndex++;
                break;
        }
    }

    // looks focused while its dropdown has the focus
    protected internal override bool HasPseudoClass(string name) => name == "focused" ? IsFocused || IsDroppedDown : base.HasPseudoClass(name);

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, BackgroundColor);
        ctx.DrawRect(pos, Size, BorderColor);

        var color = TextColor;
        var text = SelectedItem ?? "";
        float lineHeight = ctx.MeasureText(text, FontSize).Y;

        ctx.PushClip(pos + new Vector2(Padding, 0), new Vector2(MathF.Max(Size.X - Padding - ArrowSpace, 0), Size.Y));
        ctx.DrawText(text, pos + new Vector2(Padding, (Size.Y - lineHeight) / 2), color, FontSize);
        ctx.PopClip();

        // down-pointing triangle
        var tip = pos + new Vector2(Size.X - ArrowSpace / 2, Size.Y / 2 + 2);
        for (int y = 0; y < 4; y++)
            ctx.FillRect(tip - new Vector2(y, y), new Vector2(2 * y + 1, 1), color);
    }

    private sealed class DropDownList(ComboBox owner) : ListBox
    {
        // after styling, which may change the row height
        protected internal override void OnLayout(ITextMeasurer text)
        {
            Size = new Vector2(owner.Size.X, Math.Min(Items.Count, owner.MaxDropDownItems) * RowHeight);
            base.OnLayout(text);
        }

        public void ShowSelected()
        {
            if (SelectedIndex >= 0)
                ScrollToRow(SelectedIndex);
        }

        protected override void OnRowClick(int row, float x) => owner.Pick(row);

        protected internal override void OnKeyDown(Key key)
        {
            if (key == Key.Enter)
                owner.Pick(SelectedIndex);
            else
                base.OnKeyDown(key);
        }
    }
}
