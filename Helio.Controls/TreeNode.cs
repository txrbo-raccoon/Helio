namespace Helio.Controls;

[LayoutContent(nameof(Nodes))]
public class TreeNode(string text = "")
{
    public string Text { get; set; } = text;

    /// <summary>
    /// Free slot for the object the node represents
    /// </summary>
    public object? Tag { get; set; }

    public bool IsExpanded { get; set; } = true;

    public List<TreeNode> Nodes { get; } = [];
}
