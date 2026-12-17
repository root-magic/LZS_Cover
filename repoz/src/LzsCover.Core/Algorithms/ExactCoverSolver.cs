namespace LzsCover.Core.Algorithms;

using System.Diagnostics;
using System.Numerics;
using LzsCover.Core.Domain;

/// <summary>
/// Exact minimum set cover by depth-first branch and bound over 64-bit masks
/// (specification 6.2). The solver proves optimality only when the search
/// finishes without hitting a time/node limit or cancellation.
/// </summary>
public sealed class ExactCoverSolver
{
    public CoverageResult Solve(
        CoverageMatrix matrix,
        SolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        options ??= SolverOptions.Default;

        var stopwatch = Stopwatch.StartNew();
        var emptyColumns = matrix.FindEmptyColumns();
        if (emptyColumns.Count > 0)
        {
            return new CoverageResult
            {
                Kind = SolverKind.Exact,
                Status = CoverageStatus.NoCoverage,
                UncoveredColumns = emptyColumns,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                Message = "Есть обязательные столбцы без единиц: покрытие невозможно.",
            };
        }

        // Every column has a one, so all nonempty rows form a feasible bound.
        int[] bestRows = Enumerable.Range(0, matrix.Rows).Where(r => matrix.RowMask(r) != 0).ToArray();
        int bestCount = bestRows.Length;

        ulong[] masks;
        int[] originals;
        if (options.UsePreprocessing)
        {
            var reduction = new ReductionPreprocessor().Reduce(
                Enumerable.Range(0, matrix.Rows).Select(matrix.RowMask).ToArray());
            masks = reduction.Masks;
            originals = reduction.OriginalIndices;
        }
        else
        {
            masks = Enumerable.Range(0, matrix.Rows).Select(matrix.RowMask).Where(m => m != 0).ToArray();
            originals = Enumerable.Range(0, matrix.Rows).Where(i => matrix.RowMask(i) != 0).ToArray();
        }

        ulong full = matrix.FullMask;
        int rootLowerBound = LowerBound(full, masks);
        var current = new List<int>();
        long nodes = 0;
        bool cancelled = false;
        bool limitReached = false;
        bool done = false;
        var trace = options.CollectTrace ? new List<ExactTraceEvent>() : null;
        bool traceTruncated = false;
        int nextNodeId = 0;

        void Record(ExactTraceEvent item)
        {
            if (trace is null)
            {
                return;
            }

            if (trace.Count >= options.MaxTraceEvents)
            {
                traceTruncated = true;
                return;
            }

            trace.Add(item);
        }

        void Search(ulong uncovered, int depth, int parentId, int parentRow)
        {
            if (done || cancelled || limitReached)
            {
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                cancelled = true;
                return;
            }

            nodes++;
            if (options.NodeLimit is long nodeLimit && nodes > nodeLimit)
            {
                limitReached = true;
                return;
            }

            if (options.TimeLimitMs is int timeLimit && (nodes & 0x3FF) == 0 && stopwatch.ElapsedMilliseconds > timeLimit)
            {
                limitReached = true;
                return;
            }

            int nodeId = nextNodeId++;
            int lower = LowerBound(uncovered, masks);
            int column = uncovered == 0 ? -1 : ChooseColumn(uncovered, masks);
            Record(new ExactTraceEvent(
                ExactEventKind.Enter,
                nodeId,
                parentId,
                depth,
                column,
                parentRow,
                BitOperations.PopCount(uncovered),
                lower,
                bestCount));

            if (uncovered == 0)
            {
                if (depth < bestCount)
                {
                    bestCount = depth;
                    bestRows = current.Select(i => originals[i]).ToArray();
                    Record(new ExactTraceEvent(
                        ExactEventKind.Best,
                        nodeId,
                        parentId,
                        depth,
                        -1,
                        parentRow,
                        0,
                        0,
                        bestCount,
                        bestRows));
                    if (bestCount <= rootLowerBound)
                    {
                        done = true;
                    }
                }

                Record(new ExactTraceEvent(
                    ExactEventKind.Prune,
                    nodeId,
                    parentId,
                    depth,
                    -1,
                    parentRow,
                    0,
                    0,
                    bestCount,
                    null,
                    "лист"));
                return;
            }

            if (depth + lower >= bestCount)
            {
                Record(new ExactTraceEvent(
                    ExactEventKind.Prune,
                    nodeId,
                    parentId,
                    depth,
                    column,
                    parentRow,
                    BitOperations.PopCount(uncovered),
                    lower,
                    bestCount,
                    null,
                    "нижняя оценка"));
                return;
            }

            ulong bit = 1UL << column;

            var candidates = new List<(int Gain, int Index)>();
            for (int i = 0; i < masks.Length; i++)
            {
                if ((masks[i] & bit) == 0)
                {
                    continue;
                }

                int gain = BitOperations.PopCount(masks[i] & uncovered);
                if (gain > 0)
                {
                    candidates.Add((gain, i));
                }
            }

            candidates.Sort((a, b) =>
            {
                int byGain = b.Gain.CompareTo(a.Gain);
                return byGain != 0 ? byGain : originals[a.Index].CompareTo(originals[b.Index]);
            });

            foreach ((int _, int index) in candidates)
            {
                current.Add(index);
                Search(uncovered & ~masks[index], depth + 1, nodeId, originals[index]);
                current.RemoveAt(current.Count - 1);
                if (done || cancelled || limitReached)
                {
                    return;
                }
            }
        }

        if (!done || trace is not null)
        {
            Search(full, 0, -1, -1);
        }

        stopwatch.Stop();

        CoverageStatus status = cancelled
            ? CoverageStatus.Cancelled
            : limitReached
                ? CoverageStatus.LimitReached
                : CoverageStatus.ProvenOptimal;

        string message = status switch
        {
            CoverageStatus.Cancelled => "Поиск отменён; показано лучшее найденное покрытие.",
            CoverageStatus.LimitReached => "Достигнут лимит поиска.",
            _ => "Поиск завершён.",
        };

        return new CoverageResult
        {
            Kind = SolverKind.Exact,
            Status = status,
            SelectedRows = bestRows,
            CoveredColumns = matrix.CoveredColumns(bestRows),
            UncoveredColumns = Array.Empty<int>(),
            Nodes = nodes,
            ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
            Message = message,
            ExactTrace = trace?.ToArray() ?? Array.Empty<ExactTraceEvent>(),
            TraceTruncated = traceTruncated,
        };
    }

    /// <summary>Conservative lower bound: max of the gain bound and a disjoint-column packing.</summary>
    private static int LowerBound(ulong uncovered, ulong[] masks)
    {
        int columnsLeft = BitOperations.PopCount(uncovered);
        if (columnsLeft == 0)
        {
            return 0;
        }

        int maxGain = 0;
        for (int i = 0; i < masks.Length; i++)
        {
            int gain = BitOperations.PopCount(masks[i] & uncovered);
            if (gain > maxGain)
            {
                maxGain = gain;
            }
        }

        if (maxGain == 0)
        {
            return int.MaxValue / 2;
        }

        int byGain = (columnsLeft + maxGain - 1) / maxGain;

        // Pairwise incompatible columns force distinct rows.
        var incompatible = new List<int>();
        for (int column = 0; column < 64; column++)
        {
            if (((uncovered >> column) & 1UL) == 0)
            {
                continue;
            }

            bool compatible = true;
            foreach (int chosen in incompatible)
            {
                ulong pair = (1UL << column) | (1UL << chosen);
                foreach (ulong mask in masks)
                {
                    if ((mask & pair) == pair)
                    {
                        compatible = false;
                        break;
                    }
                }

                if (!compatible)
                {
                    break;
                }
            }

            if (compatible)
            {
                incompatible.Add(column);
            }
        }

        return Math.Max(byGain, incompatible.Count);
    }

    private static int ChooseColumn(ulong uncovered, ulong[] masks)
    {
        int bestColumn = -1;
        int bestCount = int.MaxValue;
        for (int column = 0; column < 64; column++)
        {
            if (((uncovered >> column) & 1UL) == 0)
            {
                continue;
            }

            ulong bit = 1UL << column;
            int count = 0;
            for (int i = 0; i < masks.Length; i++)
            {
                if ((masks[i] & bit) != 0)
                {
                    count++;
                }
            }

            if (count < bestCount)
            {
                bestCount = count;
                bestColumn = column;
            }
        }

        return bestColumn;
    }
}
