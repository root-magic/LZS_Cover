namespace LzsCover.Core.Algorithms;

using System.Diagnostics;
using System.Numerics;
using LzsCover.Core.Domain;

/// <summary>
/// Laboratory greedy method: repeatedly take the column with the fewest ones,
/// then the row with the largest gain among rows covering that column.
/// </summary>
/// <remarks>
/// The method is deterministic for a fixed matrix and tie-break policy, but it is
/// only approximate: it produces a valid (irredundant at the time of choice)
/// cover, not necessarily a minimum one.
/// </remarks>
public sealed class GreedyCoverSolver
{
    public CoverageResult Solve(
        CoverageMatrix matrix,
        SolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        options ??= SolverOptions.Default;

        var stopwatch = Stopwatch.StartNew();
        int[] counts = matrix.CountOnesPerColumn();
        var emptyColumns = matrix.FindEmptyColumns();
        if (emptyColumns.Count > 0)
        {
            return new CoverageResult
            {
                Kind = SolverKind.Greedy,
                Status = CoverageStatus.NoCoverage,
                UncoveredColumns = emptyColumns,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                Message = "Есть обязательные столбцы без единиц: покрытие невозможно.",
            };
        }

        ulong remaining = matrix.FullMask;
        var selected = new List<int>();
        var steps = new List<CoverageStep>();
        int columns = matrix.Columns;
        int rows = matrix.Rows;

        while (remaining != 0)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new CoverageResult
                {
                    Kind = SolverKind.Greedy,
                    Status = CoverageStatus.Cancelled,
                    SelectedRows = selected.ToArray(),
                    UncoveredColumns = IndicesOf(remaining, columns),
                    Steps = steps.ToArray(),
                    ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                    Message = "Поиск отменён до завершения.",
                };
            }

            int column = ChooseColumn(remaining, counts, options.TieBreak);
            int row = ChooseRow(matrix, column, remaining, options.TieBreak);
            if (row < 0)
            {
                // Defensive: an uncovered column always has a covering row unless it is empty.
                return new CoverageResult
                {
                    Kind = SolverKind.Greedy,
                    Status = CoverageStatus.NoCoverage,
                    UncoveredColumns = IndicesOf(remaining, columns),
                    Steps = steps.ToArray(),
                    ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                    Message = "Внутренняя проверка: для выбранного столбца нет строки-кандидата.",
                };
            }

            ulong rowMask = matrix.RowMask(row);
            ulong newlyCovered = rowMask & remaining;
            int gain = BitOperations.PopCount(newlyCovered);
            selected.Add(row);
            remaining &= ~rowMask;

            if (gain == 0)
            {
                throw new InvalidOperationException("Внутренняя ошибка: выбранная строка не покрывает новых столбцов.");
            }

            steps.Add(new CoverageStep(
                Index: steps.Count + 1,
                Column: column,
                CandidateCount: counts[column],
                Gain: gain,
                Row: row,
                RemainingColumns: BitOperations.PopCount(remaining),
                SelectedRows: selected.ToArray(),
                CoveredColumns: matrix.CoveredColumns(selected),
                NewlyCoveredColumns: IndicesOf(newlyCovered, columns)));
        }

        stopwatch.Stop();
        return new CoverageResult
        {
            Kind = SolverKind.Greedy,
            Status = CoverageStatus.Feasible,
            SelectedRows = selected.ToArray(),
            CoveredColumns = matrix.CoveredColumns(selected),
            UncoveredColumns = Array.Empty<int>(),
            Steps = steps.ToArray(),
            ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
            Message = "Покрытие построено. Его минимальность не доказана.",
        };
    }

    private static int ChooseColumn(ulong remaining, int[] counts, EqualityTieBreak tieBreak)
    {
        int best = -1;
        int bestCount = int.MaxValue;
        for (int column = 0; column < counts.Length; column++)
        {
            if (((remaining >> column) & 1UL) == 0)
            {
                continue;
            }

            int count = counts[column];
            bool better = count < bestCount ||
                          (tieBreak == EqualityTieBreak.LastIndex && count == bestCount);
            if (better)
            {
                best = column;
                bestCount = count;
            }
        }

        return best;
    }

    private static int ChooseRow(CoverageMatrix matrix, int column, ulong remaining, EqualityTieBreak tieBreak)
    {
        int bestRow = -1;
        int bestGain = -1;
        ulong bit = 1UL << column;

        for (int row = 0; row < matrix.Rows; row++)
        {
            ulong mask = matrix.RowMask(row);
            if ((mask & bit) == 0)
            {
                continue;
            }

            int gain = BitOperations.PopCount(mask & remaining);
            if (gain == 0)
            {
                continue;
            }

            bool better = gain > bestGain ||
                          (tieBreak == EqualityTieBreak.LastIndex && gain == bestGain);
            if (better)
            {
                bestRow = row;
                bestGain = gain;
            }
        }

        return bestRow;
    }


    private static int[] IndicesOf(ulong mask, int columns)
    {
        var result = new List<int>();
        for (int c = 0; c < columns; c++)
        {
            if (((mask >> c) & 1UL) != 0)
            {
                result.Add(c);
            }
        }

        return result.ToArray();
    }
}
