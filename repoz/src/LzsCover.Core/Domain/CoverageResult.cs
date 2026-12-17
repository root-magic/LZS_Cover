namespace LzsCover.Core.Domain;

/// <summary>Outcome of one solver run.</summary>
public sealed class CoverageResult
{
    /// <summary>Solver that produced the result.</summary>
    public required SolverKind Kind { get; init; }

    /// <summary>Status from the specification's F-10 vocabulary.</summary>
    public required CoverageStatus Status { get; init; }

    /// <summary>Selected rows as original zero-based indices, in selection order.</summary>
    public IReadOnlyList<int> SelectedRows { get; init; } = Array.Empty<int>();

    /// <summary>Columns covered by the selected rows.</summary>
    public IReadOnlyList<int> CoveredColumns { get; init; } = Array.Empty<int>();

    /// <summary>Required columns left uncovered (empty for a valid solution).</summary>
    public IReadOnlyList<int> UncoveredColumns { get; init; } = Array.Empty<int>();

    /// <summary>Greedy trace; empty for solvers that do not record one.</summary>
    public IReadOnlyList<CoverageStep> Steps { get; init; } = Array.Empty<CoverageStep>();

    /// <summary>Branch-and-bound events; empty unless <see cref="SolverOptions.CollectTrace"/> is set.</summary>
    public IReadOnlyList<ExactTraceEvent> ExactTrace { get; init; } = Array.Empty<ExactTraceEvent>();

    /// <summary>True when <see cref="SolverOptions.MaxTraceEvents"/> cut the recorded trace short.</summary>
    public bool TraceTruncated { get; init; }

    /// <summary>Branch-and-bound nodes visited (zero for non-search solvers).</summary>
    public long Nodes { get; init; }

    /// <summary>Elapsed wall-clock time in milliseconds.</summary>
    public long ElapsedMilliseconds { get; init; }

    /// <summary>Optional diagnostic attached to the status.</summary>
    public string? Message { get; init; }

    public int SolutionSize => SelectedRows.Count;

    public bool IsOptimal => Status == CoverageStatus.ProvenOptimal;

    public bool HasSolution => SelectedRows.Count > 0;

    /// <summary>Selected rows sorted ascending, for display next to the selection order.</summary>
    public IReadOnlyList<int> GetSortedRows()
    {
        var sorted = SelectedRows.ToArray();
        Array.Sort(sorted);
        return sorted;
    }
}
