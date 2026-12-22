using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Vertical list of menu items shown as a popup, opening submenus on hover.
/// The window sends it the keys while it is the topmost popup.
/// </summary>
internal sealed class MenuPopup(IReadOnlyList<MenuItem> items) : Control
{
    private const float ShortcutGap = 24;
    private const float RowHeight = 24;
    private const float SeparatorHeight = 9;
    private const float Padding = 12;
    private const float ArrowSpace = 16;
    private const float MinWidth = 120;
    private const int FontSize = 14;


    private int _hover = -1;
    // the highlight follows the keyboard instead of the mouse
    private bool _keyboard;
    private MenuPopup? _submenu;
    private int _submenuIndex = -1;

    /// <summary>
    /// Menu bar this popup (or its parent menu) opened from; Left/Right switch between its menus
    /// </summary>
    internal MenuBar? Bar { get; init; }

    internal bool IsSubmenu { get; init; }

    private Window? Window => Root as Window;

    private float RowTop(int index)
    {
        float y = 1;
        for (int i = 0; i < index; i++)
            y += items[i].IsSeparator ? SeparatorHeight : RowHeight;

        return y;
    }

    private int RowAt(Vector2 point)
    {
        float y = point.Y - AbsolutePosition.Y;
        for (int i = 0; i < items.Count; i++)
        {
            float top = RowTop(i);
            if (y >= top && y < top + (items[i].IsSeparator ? SeparatorHeight : RowHeight))
                return items[i].IsSeparator ? -1 : i;
        }

        return -1;
    }

    protected internal override void OnMouseMove(Vector2 position)
    {
        _keyboard = false;
        _hover = RowAt(position);
        if (_hover < 0 || _hover == _submenuIndex)
            return;

        if (items[_hover] is { Enabled: true, Items.Count: > 0 })
            OpenSubmenu(_hover);
        else
            CloseSubmenu();
    }

    protected internal override void OnMouseUp(Vector2 position, MouseButton button)
    {
        int row = RowAt(position);
        if (row >= 0 && items[row].Enabled)
            Activate(row);
    }

    private void Activate(int row)
    {
        if (items[row].Items.Count > 0)
        {
            OpenSubmenu(row);
            if (_keyboard)
                _submenu?.HighlightFirst();
            return;
        }

        Window?.CloseAllPopups();
        items[row].PerformClick();
    }

    internal void HighlightFirst()
    {
        _keyboard = true;
        _hover = Step(-1, 1);
    }

    // the next enabled item after `from`, wrapping around; -1 when there is none
    private int Step(int from, int step)
    {
        for (int n = 1; n <= items.Count; n++)
        {
            int index = ((from + step * n) % items.Count + items.Count) % items.Count;
            if (items[index] is { IsSeparator: false, Enabled: true })
                return index;
        }

        return -1;
    }

    protected internal override void OnKeyDown(Key key)
    {
        _keyboard = true;
        switch (key)
        {
            case Key.Down:
                _hover = Step(_hover >= 0 ? _hover : -1, 1);
                break;
            case Key.Up:
                _hover = Step(_hover >= 0 ? _hover : 0, -1);
                break;
            case Key.Right when _hover >= 0 && items[_hover] is { Enabled: true, Items.Count: > 0 }:
                Activate(_hover);
                break;
            case Key.Right:
                Bar?.OpenAdjacent(1);
                break;
            case Key.Left when IsSubmenu:
                Window?.ClosePopup(this);
                break;
            case Key.Left:
                Bar?.OpenAdjacent(-1);
                break;
            case Key.Enter or Key.Space when _hover >= 0:
                Activate(_hover);
                break;
            default:
                for (int row = 0; row < items.Count; row++)
                {
                    if (items[row] is { IsSeparator: false, Enabled: true } item && item.AccessKey == key)
                    {
                        _hover = row;
                        Activate(row);
                        break;
                    }
                }
                break;
        }
    }

    private void OpenSubmenu(int index)
    {
        CloseSubmenu();

        var submenu = new MenuPopup(items[index].Items) { Bar = Bar, IsSubmenu = true };
        _submenu = submenu;
        _submenuIndex = index;

        Window?.ShowPopup(submenu, AbsolutePosition + new Vector2(Size.X - 2, RowTop(index) - 1), closed: () =>
        {
            if (_submenu != submenu)
                return;

            _submenu = null;
            _submenuIndex = -1;
        });
    }

    private void CloseSubmenu()
    {
        if (_submenu is not null)
            Window?.ClosePopup(_submenu);
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        float width = MinWidth;
        foreach (var item in items)
        {
            float shortcut = item.Shortcut is { } gesture ? ShortcutGap + text.MeasureText(gesture.ToString(), FontSize).X : 0;
            width = MathF.Max(width, text.MeasureText(item.DisplayText, FontSize).X + shortcut + 2 * Padding + ArrowSpace);
        }

        Size = new Vector2(width, RowTop(items.Count) + 1);
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        var border = Styled("BorderColor", Color.Gray);
        ctx.FillRect(pos, Size, Styled("BackgroundColor", Color.White));

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var rowPos = pos + new Vector2(1, RowTop(i));

            if (item.IsSeparator)
            {
                ctx.FillRect(rowPos + new Vector2(4, SeparatorHeight / 2), new Vector2(Size.X - 10, 1), border);
                continue;
            }

            if (item.Enabled && (i == _submenuIndex || ((IsHovered || _keyboard) && i == _hover)))
                ctx.FillRect(rowPos, new Vector2(Size.X - 2, RowHeight), Styled("HighlightColor", Color.LightBlue));

            var color = item.Enabled ? Styled("TextColor", Color.Black) : Styled("DisabledTextColor", Color.Gray);
            float lineHeight = ctx.MeasureText(item.DisplayText, FontSize).Y;
            float textY = (RowHeight - lineHeight) / 2;
            item.DrawText(ctx, rowPos + new Vector2(Padding, textY), color, FontSize);

            if (item.Shortcut is { } gesture)
            {
                string shortcut = gesture.ToString();
                float x = Size.X - 2 - Padding - ArrowSpace - ctx.MeasureText(shortcut, FontSize).X;
                ctx.DrawText(shortcut, rowPos + new Vector2(x, textY), color, FontSize);
            }

            if (item.Items.Count > 0)
            {
                // right-pointing triangle
                var tip = rowPos + new Vector2(Size.X - 12, RowHeight / 2);
                for (int x = 0; x < 4; x++)
                    ctx.FillRect(tip - new Vector2(4 - x, 3 - x), new Vector2(1, 2 * (3 - x) + 1), color);
            }
        }

        ctx.DrawRect(pos, Size, border);
    }
}
