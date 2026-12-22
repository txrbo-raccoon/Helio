using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum MessageBoxButtons
{
    OK,
    OKCancel,
    YesNo,
    YesNoCancel
}

public enum MessageBoxResult
{
    OK,
    Cancel,
    Yes,
    No
}

/// <summary>
/// Modal message with a row of buttons, centered in the window. It does not block the caller: the result arrives through a callback.
/// </summary>
public sealed class MessageBox : Panel
{
    private const float Padding = 16;
    private const float MinWidth = 280;
    private static readonly Vector2 ButtonSize = new(80, 28);
    private const float ButtonGap = 8;

    private readonly Label? _caption;
    private readonly List<Label> _lines = [];
    private readonly List<(Button Button, MessageBoxResult Result)> _buttons = [];
    private MessageBoxResult _result;

    private MessageBox(string text, string caption, MessageBoxButtons buttons)
    {
        if (caption.Length > 0)
            Add(_caption = new Label { Text = caption, FontSize = 16 });

        // shortcut: no word wrap, only explicit line breaks; wrap at a max width if long messages need it
        foreach (var line in text.Split('\n'))
        {
            var label = new Label { Text = line.TrimEnd('\r') };
            _lines.Add(label);
            Add(label);
        }

        MessageBoxResult[] results = buttons switch
        {
            MessageBoxButtons.OKCancel => [MessageBoxResult.OK, MessageBoxResult.Cancel],
            MessageBoxButtons.YesNo => [MessageBoxResult.Yes, MessageBoxResult.No],
            MessageBoxButtons.YesNoCancel => [MessageBoxResult.Yes, MessageBoxResult.No, MessageBoxResult.Cancel],
            _ => [MessageBoxResult.OK]
        };

        // Escape and Close() without a result pick the safest answer
        _result = results.Contains(MessageBoxResult.Cancel) ? MessageBoxResult.Cancel
            : results.Contains(MessageBoxResult.No) ? MessageBoxResult.No
            : MessageBoxResult.OK;

        foreach (var result in results)
        {
            var button = new Button { Text = result.ToString(), Size = ButtonSize };
            button.Click += (_, _) => Close(result);
            _buttons.Add((button, result));
            Add(button);
        }
    }

    /// <summary>
    /// Shows a modal message box. Enter picks the first button; Escape picks Cancel, else No, else OK.
    /// </summary>
    /// <param name="closed">Called once with the chosen button</param>
    public static MessageBox Show(Window window, string text, string caption = "",
        MessageBoxButtons buttons = MessageBoxButtons.OK, Action<MessageBoxResult>? closed = null)
    {
        var box = new MessageBox(text, caption, buttons);
        window.ShowPopup(box, Vector2.Zero, closed: () => closed?.Invoke(box._result), modal: true);
        window.Focus(box);
        return box;
    }

    /// <summary>
    /// Closes the box as if the button with this result was pressed
    /// </summary>
    public void Close(MessageBoxResult result)
    {
        _result = result;
        (Root as Window)?.ClosePopup(this);
    }

    protected internal override void OnKeyDown(Key key)
    {
        if (key == Key.Enter)
            Close(_buttons[0].Result);
    }

    protected internal override void OnLayout(ITextMeasurer text)
    {
        base.OnLayout(text);

        float y = Padding;
        float width = 0;

        if (_caption is not null)
        {
            _caption.Position = new Vector2(Padding, y);
            y += _caption.Size.Y + 10;
            width = _caption.Size.X;
        }

        foreach (var line in _lines)
        {
            line.Position = new Vector2(Padding, y);
            y += line.Size.Y + 2;
            width = MathF.Max(width, line.Size.X);
        }

        float buttonsWidth = _buttons.Count * (ButtonSize.X + ButtonGap) - ButtonGap;
        var size = new Vector2(MathF.Max(MinWidth, MathF.Max(width, buttonsWidth) + 2 * Padding), y + 14 + ButtonSize.Y + Padding);

        float x = size.X - Padding - buttonsWidth;
        foreach (var (button, _) in _buttons)
        {
            button.Position = new Vector2(x, size.Y - Padding - ButtonSize.Y);
            x += ButtonSize.X + ButtonGap;
        }

        Size = size;

        if (Parent is { } layer)
            Position = (layer.Size - size) / 2;
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        base.OnDraw(ctx);
        ctx.DrawRect(AbsolutePosition, Size, Styled("BorderColor", Color.Gray));
    }
}
