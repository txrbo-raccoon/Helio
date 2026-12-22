namespace Helio.Controls;

/// <summary>
/// Keys controls react to. The runtime maps platform keycodes to these; typed characters arrive through text input.
/// </summary>
public enum Key
{
    Unknown,
    Backspace,
    Delete,
    Left,
    Right,
    Up,
    Down,
    Home,
    End,
    Enter,
    Tab,
    Escape,
    // letters and Space exist for shortcuts such as Ctrl+C; their text still arrives through text input
    A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
    Space,
    PageUp,
    PageDown,
    F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12
}

/// <summary>
/// Modifier keys held during an input event. On macOS, Command maps to <see cref="Control"/>.
/// </summary>
[Flags]
public enum KeyModifiers
{
    None = 0,
    Shift = 1,
    Control = 2,
    Alt = 4
}

/// <summary>
/// A key with modifiers, such as a menu shortcut. Written and parsed as "Ctrl+Shift+S" or "F5".
/// </summary>
public readonly record struct KeyGesture(Key Key, KeyModifiers Modifiers = KeyModifiers.None)
{
    /// <exception cref="FormatException">When the text isn't a gesture</exception>
    public static KeyGesture Parse(string text) =>
        TryParse(text, out var gesture) ? gesture : throw new FormatException($"'{text}' isn't a key gesture");

    public static bool TryParse(string text, out KeyGesture gesture)
    {
        gesture = default;
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = KeyModifiers.None;

        foreach (var part in parts[..^1])
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control" or "cmd": modifiers |= KeyModifiers.Control; break;
                case "shift": modifiers |= KeyModifiers.Shift; break;
                case "alt": modifiers |= KeyModifiers.Alt; break;
                default: return false;
            }
        }

        // names only: Enum.TryParse alone would also take numbers
        if (parts[^1] is not [not (>= '0' and <= '9'), ..] name || !Enum.TryParse(name, true, out Key key) || key == Key.Unknown)
            return false;

        gesture = new KeyGesture(key, modifiers);
        return true;
    }

    public override string ToString() =>
        (Modifiers.HasFlag(KeyModifiers.Control) ? "Ctrl+" : "")
        + (Modifiers.HasFlag(KeyModifiers.Shift) ? "Shift+" : "")
        + (Modifiers.HasFlag(KeyModifiers.Alt) ? "Alt+" : "")
        + Key;
}

public sealed class KeyEventArgs(Key key, KeyModifiers modifiers) : EventArgs
{
    public Key Key { get; } = key;
    public KeyModifiers Modifiers { get; } = modifiers;

    /// <summary>
    /// Set to stop the key from reaching menus, focus navigation and the focused control
    /// </summary>
    public bool Handled { get; set; }
}
