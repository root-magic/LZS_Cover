namespace LzsCover.App.ViewModels;

using LzsCover.Core.Domain;

/// <summary>Display projection of one <see cref="CoverageStep"/> (one-based labels).</summary>
public sealed class TraceRow
{
    public TraceRow(CoverageStep step, CoverageMatrix matrix)
    {
        Step = step;
        var before = step.CoveredColumns.Except(step.NewlyCoveredColumns).ToHashSet();
        Candidates = string.Join(", ", Enumerable.Range(0, matrix.Rows)
            .Where(r => matrix[r, step.Column])
            .Select(r => $"{r + 1}({Enumerable.Range(0, matrix.Columns).Count(c => !before.Contains(c) && matrix[r, c])})"));
    }

    public CoverageStep Step { get; }

    public int Number => Step.Index;

    public int Column => Step.Column + 1;

    public string Candidates { get; }

    public int Gain => Step.Gain;

    public int Row => Step.Row + 1;

    public int Remaining => Step.RemainingColumns;

    public string Selected => $"I{Step.Row + 1}";
}
