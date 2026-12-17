namespace LzsCover.Core.Validation;

using LzsCover.Core.Domain;

/// <summary>Independent verification outcome for a solver result.</summary>
/// <param name="IsValid">True when every required column is covered by distinct, in-range rows.</param>
/// <param name="UncoveredColumns">Columns the selected rows leave uncovered.</param>
/// <param name="InvalidRows">Indices outside the matrix or rows that cannot cover anything.</param>
/// <param name="DuplicateRows">Rows listed more than once.</param>
public sealed record CoverageValidationResult(
    bool IsValid,
    IReadOnlyList<int> UncoveredColumns,
    IReadOnlyList<int> InvalidRows,
    IReadOnlyList<int> DuplicateRows);

/// <summary>
/// Recomputes coverage from the matrix and the row indices only, without trusting
/// any solver's internal state (specification F-09 / A-04).
/// </summary>
public static class CoverageValidator
{
    public static CoverageValidationResult Validate(CoverageMatrix matrix, IEnumerable<int> selectedRows)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        ArgumentNullException.ThrowIfNull(selectedRows);

        var rows = selectedRows as IReadOnlyList<int> ?? selectedRows.ToArray();
        var invalid = new List<int>();
        var duplicates = new List<int>();
        var seen = new HashSet<int>();
        ulong covered = 0;

        foreach (int row in rows)
        {
            if ((uint)row >= (uint)matrix.Rows)
            {
                invalid.Add(row);
                continue;
            }

            if (!seen.Add(row))
            {
                duplicates.Add(row);
                continue;
            }

            covered |= matrix.RowMask(row);
        }

        var uncovered = new List<int>();
        for (int column = 0; column < matrix.Columns; column++)
        {
            if (((covered >> column) & 1UL) == 0)
            {
                uncovered.Add(column);
            }
        }

        bool valid = uncovered.Count == 0 && invalid.Count == 0 && duplicates.Count == 0;
        return new CoverageValidationResult(valid, uncovered, invalid, duplicates);
    }
}
