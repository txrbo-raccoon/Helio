namespace Helio.Controls;

/// <summary>
/// Mouse cursor shapes the runtime maps to the system cursors
/// </summary>
public enum CursorShape
{
    /// <summary>
    /// Not set: the control decides, then its parent, else the arrow
    /// </summary>
    Default,
    Arrow,
    IBeam,
    Hand,
    Wait,
    Crosshair,

    /// <summary>
    /// Left-right resize
    /// </summary>
    SizeWE,

    /// <summary>
    /// Up-down resize
    /// </summary>
    SizeNS,
    SizeAll,
    No
}
