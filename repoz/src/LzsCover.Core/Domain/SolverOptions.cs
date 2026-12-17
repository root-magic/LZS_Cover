namespace LzsCover.Core.Domain;

/// <summary>Tie-breaking policy when several columns or rows are equally good.</summary>
public enum EqualityTieBreak
{
    /// <summary>First from the left (columns) or from the top (rows); the manual's default.</summary>
    FirstIndex,

    /// <summary>Last from the left (columns) or from the bottom (rows).</summary>
    LastIndex,
}

/// <summary>Options shared by the solvers.</summary>
public sealed record SolverOptions
{
    public static SolverOptions Default { get; } = new();

    /// <summary>Wall-clock limit for the exact search; <see langword="null"/> means no limit.</summary>
    public int? TimeLimitMs { get; init; }

    /// <summary>Maximum number of branch-and-bound nodes; <see langword="null"/> means no limit.</summary>
    public long? NodeLimit { get; init; }

    /// <summary>Deterministic tie-breaking policy.</summary>
    public EqualityTieBreak TieBreak { get; init; } = EqualityTieBreak.FirstIndex;

    /// <summary>Collapse duplicates and drop dominated rows before the exact search.</summary>
    public bool UsePreprocessing { get; init; } = true;

    /// <summary>Reserved for optimal-solution enumeration; the shipped UI requests one solution.</summary>
    public int MaxOptimalSolutions { get; init; } = 1;

    /// <summary>Record branch-and-bound events for the search-tree view.</summary>
    public bool CollectTrace { get; init; }

    /// <summary>
    /// Upper bound on recorded search events. Protects memory on long searches:
    /// the view then shows a truncated tree instead of millions of nodes.
    /// </summary>
    public int MaxTraceEvents { get; init; } = 20_000;
}
