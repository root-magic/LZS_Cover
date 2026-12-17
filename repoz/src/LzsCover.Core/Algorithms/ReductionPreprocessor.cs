namespace LzsCover.Core.Algorithms;

using System.Numerics;

/// <summary>Rows removed by <see cref="ReductionPreprocessor"/>, with original indices kept for display.</summary>
public sealed record ReductionOutcome(
    ulong[] Masks,
    int[] OriginalIndices,
    int RemovedZeroRows,
    int RemovedDuplicates,
    int RemovedDominated)
{
    public int Count => Masks.Length;
}

/// <summary>
/// Pre-processing for the exact solver (specification 6.2, step 1): drop empty
/// rows, collapse duplicate masks, and drop rows dominated by a strict superset.
/// All three operations preserve the minimum cover size.
/// </summary>
public sealed class ReductionPreprocessor
{
    public ReductionOutcome Reduce(IReadOnlyList<ulong> rowMasks)
    {
        ArgumentNullException.ThrowIfNull(rowMasks);

        int removedZero = 0;
        int removedDuplicates = 0;
        int removedDominated = 0;

        var unique = new List<(ulong Mask, int Index)>(rowMasks.Count);
        var seen = new Dictionary<ulong, int>();
        for (int i = 0; i < rowMasks.Count; i++)
        {
            ulong mask = rowMasks[i];
            if (mask == 0)
            {
                removedZero++;
                continue;
            }

            if (seen.TryGetValue(mask, out int first))
            {
                removedDuplicates++;
                _ = first;
                continue;
            }

            seen.Add(mask, i);
            unique.Add((mask, i));
        }

        var survivors = new List<(ulong Mask, int Index)>(unique.Count);
        for (int i = 0; i < unique.Count; i++)
        {
            bool dominated = false;
            for (int j = 0; j < unique.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                // j strictly covers everything i covers, so i can always be replaced by j.
                if ((unique[i].Mask | unique[j].Mask) == unique[j].Mask &&
                    BitOperations.PopCount(unique[j].Mask) > BitOperations.PopCount(unique[i].Mask))
                {
                    dominated = true;
                    break;
                }
            }

            if (dominated)
            {
                removedDominated++;
            }
            else
            {
                survivors.Add(unique[i]);
            }
        }

        survivors.Sort((a, b) => a.Index.CompareTo(b.Index));
        return new ReductionOutcome(
            survivors.Select(s => s.Mask).ToArray(),
            survivors.Select(s => s.Index).ToArray(),
            removedZero,
            removedDuplicates,
            removedDominated);
    }
}
