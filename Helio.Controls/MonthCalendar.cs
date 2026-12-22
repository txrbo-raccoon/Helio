using System.Drawing;
using System.Globalization;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Month grid to pick a date: arrows in the header change month, a click picks a day. Keys: arrows move by day and week,
/// PageUp/PageDown by month, Enter or Space picks the selected date.
/// </summary>
public class MonthCalendar : Control
{
    protected override bool IsTabStopByDefault => true;
    protected internal override bool AcceptsEnter => true;

    private const float HeaderHeight = 28;
    private const float DayNamesHeight = 20;
    private const int Weeks = 6;

    /// <summary>
    /// Culture name for month and day names and the first day of the week; empty uses the current culture
    /// </summary>
    public string Culture { get; set; } = "";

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
    private Color? _selectedTextColor;
    public Color SelectedTextColor { get => _selectedTextColor ?? Styled(nameof(SelectedTextColor), Color.Empty); set => _selectedTextColor = value; }

    private DateTime? _selectedDate;

    /// <summary>
    /// Date only; setting it shows its month
    /// </summary>
    public DateTime? SelectedDate
    {
        get => _selectedDate;
        set
        {
            value = value?.Date;
            if (value is { } date)
                DisplayMonth = date;
            if (_selectedDate == value)
                return;

            _selectedDate = value;
            SelectedDateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private DateTime _displayMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    /// <summary>
    /// First day of the month shown
    /// </summary>
    public DateTime DisplayMonth
    {
        get => _displayMonth;
        set => _displayMonth = new DateTime(value.Year, value.Month, 1);
    }

    public event EventHandler? SelectedDateChanged;

    /// <summary>
    /// A day was clicked, or Enter/Space pressed, picking <see cref="SelectedDate"/>
    /// </summary>
    public event EventHandler? DateSelected;

    private int _hover = -1;

    public MonthCalendar()
    {
        Size = new Vector2(224, HeaderHeight + DayNamesHeight + Weeks * 24 + 1);
    }

    private CultureInfo CultureInfo => Cultures.Get(Culture);

    private float CellWidth => Size.X / 7;
    private float CellHeight => MathF.Max(Size.Y - HeaderHeight - DayNamesHeight, 0) / Weeks;

    // date in the first cell: the start of the week holding the 1st
    private DateTime FirstCell
    {
        get
        {
            int offset = ((int)DisplayMonth.DayOfWeek - (int)CultureInfo.DateTimeFormat.FirstDayOfWeek + 7) % 7;
            return DisplayMonth.AddDays(-offset);
        }
    }

    private int CellAt(Vector2 point)
    {
        var local = point - AbsolutePosition - new Vector2(0, HeaderHeight + DayNamesHeight);
        if (local.X < 0 || local.Y < 0 || local.X >= Size.X || CellHeight <= 0)
            return -1;

        int column = Math.Min((int)(local.X / CellWidth), 6), row = (int)(local.Y / CellHeight);
        return row < Weeks ? row * 7 + column : -1;
    }

    private void Pick(DateTime date)
    {
        SelectedDate = date;
        DateSelected?.Invoke(this, EventArgs.Empty);
    }

    private void Move(int days) => SelectedDate = (SelectedDate ?? DisplayMonth).AddDays(days);

    protected internal override void OnMouseDown(Vector2 position, MouseButton button)
    {
        if (button != MouseButton.Left)
            return;

        var local = position - AbsolutePosition;
        if (local.Y < HeaderHeight)
        {
            if (local.X < HeaderHeight)
                DisplayMonth = DisplayMonth.AddMonths(-1);
            else if (local.X >= Size.X - HeaderHeight)
                DisplayMonth = DisplayMonth.AddMonths(1);
            return;
        }

        if (CellAt(position) is >= 0 and var cell)
            Pick(FirstCell.AddDays(cell));
    }

    protected internal override void OnMouseMove(Vector2 position) => _hover = CellAt(position);

    protected internal override void OnKeyDown(Key key)
    {
        switch (key)
        {
            case Key.Left: Move(-1); break;
            case Key.Right: Move(1); break;
            case Key.Up: Move(-7); break;
            case Key.Down: Move(7); break;
            case Key.PageUp: SelectedDate = (SelectedDate ?? DisplayMonth).AddMonths(-1); break;
            case Key.PageDown: SelectedDate = (SelectedDate ?? DisplayMonth).AddMonths(1); break;
            case Key.Enter or Key.Space: Pick(SelectedDate ?? DisplayMonth); break;
        }
    }

    protected internal override bool OnMouseWheel(Vector2 delta)
    {
        DisplayMonth = DisplayMonth.AddMonths(delta.Y > 0 ? -1 : 1);
        return true;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        var culture = CultureInfo;
        ctx.FillRect(pos, Size, BackgroundColor);

        // header: < month year >
        string title = DisplayMonth.ToString("Y", culture);
        if (title.Length > 0)
            title = char.ToUpper(title[0], culture) + title[1..];
        var titleSize = ctx.MeasureText(title, FontSize);
        ctx.DrawText(title, pos + new Vector2((Size.X - titleSize.X) / 2, (HeaderHeight - titleSize.Y) / 2), TextColor, FontSize);
        Shapes.FillSideArrow(ctx, pos + new Vector2(HeaderHeight / 2, HeaderHeight / 2), left: true, TextColor);
        Shapes.FillSideArrow(ctx, pos + new Vector2(Size.X - HeaderHeight / 2, HeaderHeight / 2), left: false, TextColor);

        var names = culture.DateTimeFormat.ShortestDayNames;
        int first = (int)culture.DateTimeFormat.FirstDayOfWeek;
        var dimmed = Styled("DisabledTextColor", Color.Gray);
        for (int column = 0; column < 7; column++)
        {
            string name = names[(first + column) % 7];
            var size = ctx.MeasureText(name, FontSize - 2);
            ctx.DrawText(name, pos + new Vector2(column * CellWidth + (CellWidth - size.X) / 2, HeaderHeight + (DayNamesHeight - size.Y) / 2), dimmed, FontSize - 2);
        }

        var today = DateTime.Today;
        var highlight = Styled("HighlightColor", Color.LightBlue);
        for (int cell = 0; cell < Weeks * 7; cell++)
        {
            var date = FirstCell.AddDays(cell);
            var cellPos = pos + new Vector2(cell % 7 * CellWidth, HeaderHeight + DayNamesHeight + cell / 7 * CellHeight);
            var cellSize = new Vector2(CellWidth, CellHeight);
            bool selected = date == SelectedDate;

            if (selected)
                ctx.FillRect(cellPos, cellSize, SelectionColor);
            else if (IsHovered && cell == _hover)
                ctx.FillRect(cellPos, cellSize, highlight);

            if (date == today)
                ctx.DrawRect(cellPos, cellSize, SelectionColor);

            string day = date.Day.ToString(culture);
            var size = ctx.MeasureText(day, FontSize);
            var color = selected ? SelectedTextColor : date.Month == DisplayMonth.Month ? TextColor : dimmed;
            ctx.DrawText(day, cellPos + (cellSize - size) / 2, color, FontSize);
        }

        ctx.DrawRect(pos, Size, BorderColor);
    }
}
