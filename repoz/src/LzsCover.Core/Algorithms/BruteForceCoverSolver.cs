namespace LzsCover.Core.Algorithms;

using System.Diagnostics;
using System.Numerics;
using LzsCover.Core.Domain;

/// <summary>
/// Exhaustive subset enumeration used as the test oracle (acceptance A-02).
/// Only for small matrices: the search is O(2^rows).
/// </summary>
public sealed class BruteForceCoverSolver
{
    public const int MaxSupportedRows = 22;

    public CoverageResult Solve(CoverageMatrix matrix, SolverOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (matrix.Rows > MaxSupportedRows)
        {
            throw new ArgumentOutOfRangeException(
                nameof(matrix),
                $"Полный перебор ограничен {MaxSupportedRows} строками, получено {matrix.Rows}.");
        }

        var stopwatch = Stopwatch.StartNew();
        var emptyColumns = matrix.FindEmptyColumns();
        if (emptyColumns.Count > 0)
        {
            return new CoverageResult
            {
                Kind = SolverKind.BruteForce,
                Status = CoverageStatus.NoCoverage,
                UncoveredColumns = emptyColumns,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
            };
        }

        ulong[] masks = Enumerable.Range(0, matrix.Rows).Select(matrix.RowMask).ToArray();
        ulong full = matrix.FullMask;
        int[]? best = null;
        int bestCount = int.MaxValue;
        long combinations = 1L << matrix.Rows;

        for (long subset = 1; subset < combinations; subset++)
        {
            int size = BitOperations.PopCount((ulong)subset);
            if (size >= bestCount)
            {
                continue;
            }

            ulong covered = 0;
            ulong bits = (ulong)subset;
            while (bits != 0)
            {
                int row = BitOperations.TrailingZeroCount(bits);
                covered |= masks[row];
                bits &= bits - 1;
            }

            if ((covered & full) == full)
            {
                bestCount = size;
                best = Enumerable.Range(0, matrix.Rows)
                    .Where(r => ((subset >> r) & 1L) != 0)
                    .ToArray();
                if (bestCount == 1)
                {
                    break;
                }
            }
        }

        stopwatch.Stop();
        if (best is null)
        {
            return new CoverageResult
            {
                Kind = SolverKind.BruteForce,
                Status = CoverageStatus.NoCoverage,
                UncoveredColumns = matrix.FindEmptyColumns(),
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
            };
        }

        return new CoverageResult
        {
            Kind = SolverKind.BruteForce,
            Status = CoverageStatus.ProvenOptimal,
            SelectedRows = best,
            CoveredColumns = matrix.CoveredColumns(best),
            UncoveredColumns = Array.Empty<int>(),
            ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
            Message = "Полный перебор подмножеств строк.",
        };
    }
}
