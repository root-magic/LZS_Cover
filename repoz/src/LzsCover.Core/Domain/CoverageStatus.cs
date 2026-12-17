namespace LzsCover.Core.Domain;

/// <summary>Which solver produced a <see cref="CoverageResult"/>.</summary>
public enum SolverKind
{
    /// <summary>Greedy method from the lab manual (approximate).</summary>
    Greedy,

    /// <summary>Exact branch-and-bound search.</summary>
    Exact,

    /// <summary>Exhaustive subset enumeration; oracle for small matrices only.</summary>
    BruteForce,
}

/// <summary>Result status vocabulary from the specification (F-10).</summary>
public enum CoverageStatus
{
    /// <summary>A solution is found and its minimality is proven.</summary>
    ProvenOptimal,

    /// <summary>A valid solution exists, but minimality is not proven (greedy).</summary>
    Feasible,

    /// <summary>No set of rows can cover every required column.</summary>
    NoCoverage,

    /// <summary>The user cancelled the search.</summary>
    Cancelled,

    /// <summary>A time or node limit ended the search before optimality was proven.</summary>
    LimitReached,
}
