using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

/// <summary>
/// Checking it unchecks the other radio buttons with the same parent and <see cref="GroupName"/>
/// </summary>
public class RadioButton : Control
{
    protected override bool IsTabStopByDefault => true;

    private const float TextGap = 6;

    public string Text { get; set; } = "";

    /// <summary>
    /// Splits the radio buttons of one parent into independent groups
    /// </summary>
    public string GroupName { get; set; } = "";

    private int? _fontSize;
    public int FontSize { get => _fontSize ?? Styled(nameof(FontSize), 14); set => _fontSize = value; }
    private Color? _textColor;
    public Color TextColor { get => _textColor ?? Styled(nameof(TextColor), Color.Empty); set => _textColor = value; }
    private Color? _boxColor;
    public Color BoxColor { get => _boxColor ?? Styled(nameof(BoxColor), Color.Empty); set => _boxColor = value; }
    private Color? _borderColor;
    public Color BorderColor { get => _borderColor ?? Styled(nameof(BorderColor), Color.Empty); set => _borderColor = value; }
    private Color? _checkColor;
    public Color CheckColor { get => _checkColor ?? Styled(nameof(CheckColor), Color.Empty); set => _checkColor = value; }

    private bool _checked;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
                return;

            _checked = value;

            if (value && Parent is not null)
            {
                foreach (var other in Parent.Children.OfType<RadioButton>())
                {
                    if (other != this && other.GroupName == GroupName)
                        other.Checked = false;
                }
            }

            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? CheckedChanged;

    protected internal override void OnClick() => Checked = true;

    /// <summary>
    /// The visible, enabled radio buttons of this one's group, in child order
    /// </summary>
    internal List<RadioButton> Group() =>
        Parent?.Children.OfType<RadioButton>().Where(x => x.GroupName == GroupName && x.IsVisible && x.Enabled).ToList() ?? [this];

    // arrows check and focus the previous or next radio of the group, wrapping around
    protected internal override void OnKeyDown(Key key)
    {
        int step = key switch
        {
            Key.Up or Key.Left => -1,
            Key.Down or Key.Right => 1,
            _ => 0
        };

        if (key == Key.Space)
            OnClick();

        var group = Group();
        int index = group.IndexOf(this);
        if (step == 0 || index < 0 || group.Count < 2)
            return;

        var next = group[(index + step + group.Count) % group.Count];
        next.Checked = true;
        (Root as Window)?.Focus(next);
    }

    protected internal override bool HasPseudoClass(string name) => name == "checked" ? Checked : base.HasPseudoClass(name);

    protected internal override void OnLayout(ITextMeasurer text)
    {
        var textSize = text.MeasureText(Text, FontSize);
        Size = new Vector2(FontSize + TextGap + textSize.X, MathF.Max(FontSize, textSize.Y));
    }

    protected internal override void OnDraw(IRenderContext ctx)
    {
        var pos = AbsolutePosition;
        float radius = FontSize / 2f;
        var center = pos + new Vector2(radius, Size.Y / 2);

        Shapes.FillCircle(ctx, center, radius, BorderColor);
        Shapes.FillCircle(ctx, center, radius - 1, BoxColor);

        if (_checked)
            Shapes.FillCircle(ctx, center, radius - 4, CheckColor);

        var textSize = ctx.MeasureText(Text, FontSize);
        ctx.DrawText(Text, pos + new Vector2(FontSize + TextGap, (Size.Y - textSize.Y) / 2), TextColor, FontSize);
    }
}
