namespace LzsCover.Core.Domain;

/// <summary>Kind of an exact-search trace event.</summary>
public enum ExactEventKind
{
    /// <summary>A search node was entered.</summary>
    Enter,

    /// <summary>The node was cut off without exploring its children.</summary>
    Prune,

    /// <summary>A new best solution was recorded.</summary>
    Best,
}

/// <summary>One event of the branch-and-bound walk, used by the search-tree view.</summary>
/// <param name="Kind">Event kind.</param>
/// <param name="NodeId">Identifier of the node the event belongs to.</param>
/// <param name="ParentId">Parent node, or -1 for the root.</param>
/// <param name="Depth">Number of rows already selected on the path to the node.</param>
/// <param name="Column">Column the node branches on, or -1 when unknown.</param>
/// <param name="Row">Row that led to this node, or -1 for the root.</param>
/// <param name="Uncovered">Uncovered columns at the node.</param>
/// <param name="LowerBound">Lower bound at the node.</param>
/// <param name="BestSize">Best known solution size when the event was recorded.</param>
/// <param name="BestRows">Solution rows for <see cref="ExactEventKind.Best"/>.</param>
/// <param name="Reason">Human-readable prune reason.</param>
public sealed record ExactTraceEvent(
    ExactEventKind Kind,
    int NodeId,
    int ParentId,
    int Depth,
    int Column,
    int Row,
    int Uncovered,
    int LowerBound,
    int BestSize,
    IReadOnlyList<int>? BestRows = null,
    string? Reason = null);
