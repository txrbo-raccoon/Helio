using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public class ListBox : ListControl
{
    public List<string> Items { get; } = [];

    private int _selectedIndex = -1;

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

    public event EventHandler? SelectionChanged;

    protected override int RowCount => Items.Count;

    protected override int SelectedRow
    {
        get => SelectedIndex;
        set => SelectedIndex = value;
    }

    protected override float RowWidth(int row, ITextMeasurer text) => RowTextWidth(text, Items[row], 0);

    protected override void DrawRow(IRenderContext ctx, int row, Vector2 position, Vector2 size, Color textColor) =>
        DrawRowText(ctx, Items[row], position, 0, textColor);
}
