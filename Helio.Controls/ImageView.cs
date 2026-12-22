using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

public enum ImageStretch
{
    /// <summary>
    /// Natural size at the top-left corner, cut at the edges
    /// </summary>
    None,

    /// <summary>
    /// Fills the control, ignoring the aspect ratio
    /// </summary>
    Fill,

    /// <summary>
    /// As large as fits while keeping the aspect ratio, centered
    /// </summary>
    Uniform
}

/// <summary>
/// Shows an image file (PNG, JPG, BMP, GIF...). A missing or unreadable file shows a placeholder frame with the file name.
/// </summary>
public class ImageView : Control
{
    /// <summary>
    /// Path to the image, absolute or relative to <see cref="Assets.BaseDirectory"/>
    /// </summary>
    public string Source { get; set; } = "";

    public ImageStretch Stretch { get; set; } = ImageStretch.Uniform;

    private Color? _borderColor;
    /// <summary>
    /// Placeholder frame color
    /// </summary>
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }
    private Color? _textColor;
    /// <summary>
    /// Placeholder text color
    /// </summary>
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }

    public string FullPath => Source.Length == 0 ? "" : Assets.Resolve(Source);

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        var path = FullPath;

        ctx.PushClip(pos, Size);

        if (path.Length > 0 && ctx.ImageSize(path) is { } natural && natural.X > 0 && natural.Y > 0)
        {
            var size = Stretch switch
            {
                ImageStretch.Fill => Size,
                ImageStretch.Uniform => natural * MathF.Min(Size.X / natural.X, Size.Y / natural.Y),
                _ => natural
            };

            var offset = Stretch == ImageStretch.Uniform ? (Size - size) / 2 : Vector2.Zero;
            ctx.DrawImage(path, pos + offset, size);
        }
        else
        {
            ctx.DrawRect(pos, Size, BorderColor);
            ctx.DrawText(Source.Length == 0 ? "Image" : Path.GetFileName(Source), pos + new Vector2(4), TextColor, 12);
        }

        ctx.PopClip();
    }
}
