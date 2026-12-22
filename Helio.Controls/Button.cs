using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public class Button : Control
{
    protected override bool IsTabStopByDefault => true;
    protected internal override bool AcceptsEnter => true;

    public string Text { get; set; } = "";
    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _backgroundColor;
    public Color BackgroundColor { get => _backgroundColor ?? Styled(nameof(BackgroundColor), Color.Empty); set => _backgroundColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }

    /// <summary>
    /// Clicked by Enter anywhere in the window, unless the focused control takes Enter itself. Matches <c>:default</c>.
    /// </summary>
    public bool IsDefault { get; set; }

    /// <summary>
    /// Clicked by Escape anywhere in the window while no popup is open
    /// </summary>
    public bool IsCancel { get; set; }

    /// <summary>
    /// Image above the text (centered when there is no text), absolute or relative to <see cref="Assets.BaseDirectory"/>.
    /// It is shrunk to fit, never enlarged.
    /// </summary>
    public string Image { get; set; } = "";

    public event EventHandler? Click;

    protected internal override void OnClick() => Click?.Invoke(this, EventArgs.Empty);

    protected internal override void OnKeyDown(Key key)
    {
        if (key is Key.Enter or Key.Space)
            OnClick();
    }

    protected internal override bool HasPseudoClass(string name) => name == "default" ? IsDefault : base.HasPseudoClass(name);

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        ctx.FillRect(pos, Size, BackgroundColor);
        ctx.DrawRect(pos, Size, BorderColor);

        var textSize = TextBlock.Measure(ctx, Text, FontSize);
        var textPos = pos + (Size - textSize) / 2;

        if (Image.Length > 0 && Assets.Resolve(Image) is var path && ctx.ImageSize(path) is { X: > 0, Y: > 0 } natural)
        {
            const float pad = 4;
            float textRoom = Text.Length > 0 ? textSize.Y + pad : 0;
            var room = new Vector2(Size.X - 2 * pad, Size.Y - 2 * pad - textRoom);
            if (room is { X: > 0, Y: > 0 })
            {
                var size = natural * MathF.Min(1, MathF.Min(room.X / natural.X, room.Y / natural.Y));
                ctx.DrawImage(path, pos + new Vector2((Size.X - size.X) / 2, pad + (room.Y - size.Y) / 2), size);
                textPos.Y = pos.Y + Size.Y - pad - textSize.Y;
            }
        }

        // '\n' breaks lines, each centered
        TextBlock.Draw(ctx, Text, new System.Numerics.Vector2(pos.X, textPos.Y), Size.X, FontSize, TextColor, TextAlign.Center);
    }
}
