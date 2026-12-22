namespace Helio.Controls;

/// <summary>
/// Parent edges a control keeps its distance to when the parent resizes.
/// Anchored to both edges of an axis it stretches; to neither it stays centered.
/// </summary>
[Flags]
public enum Anchor
{
    None = 0,
    Top = 1,
    Bottom = 2,
    Left = 4,
    Right = 8,
    All = Top | Bottom | Left | Right
}

/// <summary>
/// Parent edge a control sticks to, taking its full length (WinForms semantics)
/// </summary>
public enum DockStyle
{
    None,
    Top,
    Bottom,
    Left,
    Right,

    /// <summary>
    /// Takes whatever room the other docked siblings leave
    /// </summary>
    Fill
}
