namespace LzsCover.Core.Domain;

/// <summary>One recorded iteration of a solver, used by the step-by-step trace view.</summary>
/// <param name="Index">One-based step number.</param>
/// <param name="Column">Chosen column (zero-based index).</param>
/// <param name="CandidateCount">Rows that cover the chosen column.</param>
/// <param name="Gain">Newly covered columns contributed by the chosen row.</param>
/// <param name="Row">Chosen row (zero-based original index).</param>
/// <param name="RemainingColumns">Columns still uncovered after the step.</param>
/// <param name="SelectedRows">Rows selected so far, in selection order.</param>
/// <param name="CoveredColumns">Columns covered so far.</param>
/// <param name="NewlyCoveredColumns">Columns covered by this step's row and not covered before.</param>
public sealed record CoverageStep(
    int Index,
    int Column,
    int CandidateCount,
    int Gain,
    int Row,
    int RemainingColumns,
    IReadOnlyList<int> SelectedRows,
    IReadOnlyList<int> CoveredColumns,
    IReadOnlyList<int> NewlyCoveredColumns);
