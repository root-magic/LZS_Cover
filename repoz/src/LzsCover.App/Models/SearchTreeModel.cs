namespace LzsCover.App.Models;

using LzsCover.Core.Domain;

/// <summary>One node of the branch-and-bound tree built from <see cref="ExactTraceEvent"/>s.</summary>
public sealed class SearchTreeNode
{
    public required int Id { get; init; }

    public required int ParentId { get; init; }

    public required int Depth { get; init; }

    public required int Column { get; init; }

    /// <summary>Column that was being covered when the parent chose this node's row.</summary>
    public required int BranchColumn { get; init; }

    public required int Row { get; init; }

    public required int Uncovered { get; init; }

    public required int LowerBound { get; init; }

    public required int BestSize { get; init; }

    public bool Pruned { get; set; }

    public bool IsLeaf { get; set; }

    public bool OnBestPath { get; set; }

    public string? PruneReason { get; set; }

    public bool IsRoot => ParentId < 0;

    /// <summary>One-based row number that led here, or a dot for the root.</summary>
    public string Label => IsRoot ? "R" : (Row + 1).ToString();
}

/// <summary>Immutable search tree plus summary numbers for the view.</summary>
public sealed class SearchTreeModel
{
    private SearchTreeModel(
        IReadOnlyList<SearchTreeNode> nodes,
        IReadOnlyList<(SearchTreeNode Parent, SearchTreeNode Child)> edges,
        int bestSize,
        int prunedCount)
    {
        Nodes = nodes;
        Edges = edges;
        BestSize = bestSize;
        PrunedCount = prunedCount;
    }

    public IReadOnlyList<SearchTreeNode> Nodes { get; }

    public IReadOnlyList<(SearchTreeNode Parent, SearchTreeNode Child)> Edges { get; }

    public int BestSize { get; }

    public int PrunedCount { get; }

    public static SearchTreeModel? Build(IReadOnlyList<ExactTraceEvent> trace)
    {
        if (trace.Count == 0)
        {
            return null;
        }

        var byId = new Dictionary<int, SearchTreeNode>();
        var order = new List<SearchTreeNode>();
        foreach (ExactTraceEvent item in trace)
        {
            if (item.Kind != ExactEventKind.Enter || byId.ContainsKey(item.NodeId))
            {
                continue;
            }

            var node = new SearchTreeNode
            {
                Id = item.NodeId,
                ParentId = item.ParentId,
                Depth = item.Depth,
                Column = item.Column,
                BranchColumn = item.ParentId >= 0 && byId.TryGetValue(item.ParentId, out SearchTreeNode? parentNode)
                    ? parentNode.Column
                    : item.Column,
                Row = item.Row,
                Uncovered = item.Uncovered,
                LowerBound = item.LowerBound,
                BestSize = item.BestSize,
            };

            byId.Add(node.Id, node);
            order.Add(node);
        }

        if (order.Count == 0)
        {
            return null;
        }

        int bestSize = 0;
        var bestNodes = new List<int>();
        foreach (ExactTraceEvent item in trace)
        {
            if (item.Kind == ExactEventKind.Prune && byId.TryGetValue(item.NodeId, out SearchTreeNode? pruned))
            {
                if (item.Reason == "лист")
                {
                    pruned.IsLeaf = true;
                }
                else
                {
                    pruned.Pruned = true;
                    pruned.PruneReason = item.Reason;
                }
            }
            else if (item.Kind == ExactEventKind.Best)
            {
                bestSize = item.BestSize;
                bestNodes.Add(item.NodeId);
            }
        }

        // Mark the best leaf and its ancestors so the view can emphasise the winning path.
        foreach (int leafId in bestNodes)
        {
            int current = leafId;
            while (byId.TryGetValue(current, out SearchTreeNode? node))
            {
                node.OnBestPath = true;
                current = node.ParentId;
            }
        }

        var edges = new List<(SearchTreeNode, SearchTreeNode)>();
        foreach (SearchTreeNode node in order)
        {
            if (node.ParentId >= 0 && byId.TryGetValue(node.ParentId, out SearchTreeNode? parent))
            {
                edges.Add((parent, node));
            }
        }

        return new SearchTreeModel(order, edges, bestSize, order.Count(n => n.Pruned));
    }
}
