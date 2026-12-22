using System.Drawing;
using System.Numerics;
using Helio.Rendering;

namespace Helio.Controls;

[LayoutContent(nameof(Nodes))]
public class TreeView : ListControl
{
    private const float ExpanderSize = 9;

    public float Indent { get; set; } = 16;

    public List<TreeNode> Nodes { get; } = [];

    // visible nodes in display order, rebuilt before every draw and input
    private readonly List<(TreeNode Node, int Depth)> _rows = [];

    private TreeNode? _selectedNode;

    public TreeNode? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (_selectedNode == value)
                return;

            _selectedNode = value;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? SelectionChanged;

    protected override int RowCount => _rows.Count;

    protected override int SelectedRow
    {
        get => _rows.FindIndex(row => row.Node == _selectedNode);
        set => SelectedNode = value >= 0 && value < _rows.Count ? _rows[value].Node : null;
    }

    protected override void UpdateRows()
    {
        _rows.Clear();

        foreach (var node in Nodes)
            AddRows(node, 0);
    }

    private void AddRows(TreeNode node, int depth)
    {
        _rows.Add((node, depth));

        if (!node.IsExpanded)
            return;

        foreach (var child in node.Nodes)
            AddRows(child, depth + 1);
    }

    protected override void OnRowClick(int row, float x)
    {
        var (node, depth) = _rows[row];
        float expander = depth * Indent;

        if (node.Nodes.Count > 0 && x >= expander && x < expander + Indent)
            node.IsExpanded = !node.IsExpanded;
        else
            SelectedNode = node;
    }

    protected internal override void OnKeyDown(Key key)
    {
        UpdateRows();
        int row = SelectedRow;

        if (row < 0 || key is not (Key.Left or Key.Right))
        {
            base.OnKeyDown(key);
            return;
        }

        var (node, depth) = _rows[row];

        if (key == Key.Right)
        {
            node.IsExpanded = true;
        }
        else if (node.IsExpanded && node.Nodes.Count > 0)
        {
            node.IsExpanded = false;
        }
        else
        {
            // the parent is the closest row above with one level less
            for (int i = row - 1; i >= 0; i--)
            {
                if (_rows[i].Depth == depth - 1)
                {
                    SelectedNode = _rows[i].Node;
                    break;
                }
            }
        }
    }

    protected override float RowWidth(int row, ITextMeasurer text) => RowTextWidth(text, _rows[row].Node.Text, (_rows[row].Depth + 1) * Indent);

    protected override void DrawRow(IRenderContext ctx, int row, Vector2 position, Vector2 size, Color textColor)
    {
        var (node, depth) = _rows[row];
        float x = depth * Indent;

        if (node.Nodes.Count > 0)
        {
            var box = position + new Vector2(x + (Indent - ExpanderSize) / 2, (size.Y - ExpanderSize) / 2);
            ctx.DrawRect(box, new Vector2(ExpanderSize), textColor);
            ctx.FillRect(box + new Vector2(2, 4), new Vector2(5, 1), textColor);

            if (!node.IsExpanded)
                ctx.FillRect(box + new Vector2(4, 2), new Vector2(1, 5), textColor);
        }

        DrawRowText(ctx, node.Text, position, x + Indent, textColor);
    }
}
