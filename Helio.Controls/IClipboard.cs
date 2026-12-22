namespace Helio.Controls;

/// <summary>
/// Clipboard text. The runtime provides the system clipboard; without it, <see cref="Window"/> keeps text in memory.
/// </summary>
public interface IClipboard
{
    string Text { get; set; }
}

/// <summary>
/// Clipboard private to the process, used when no system clipboard is available
/// </summary>
public sealed class MemoryClipboard : IClipboard
{
    public string Text { get; set; } = "";
}
