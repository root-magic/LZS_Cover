namespace LzsCover.Tests;

using LzsCover.Core.Algorithms;
using LzsCover.Core.Domain;
using LzsCover.Core.SelfTest;

internal static class GreedyCoverSolverTests
{
    private static readonly CoverageMatrix Counterexample = SelfTestRunner.Counterexample5x7;

    [Test("жадный: контрпример даёт допустимое покрытие из трёх строк")]
    public static void CounterexampleProducesValidCover()
    {
        var result = new GreedyCoverSolver().Solve(Counterexample);
        Check.Equal(CoverageStatus.Feasible, result.Status);
        Check.Equal(3, result.SolutionSize);
        Check.Equal(3, result.Steps.Count);
        Check.True(result.CoveredColumns.Count == Counterexample.Columns);
    }

    [Test("жадный: первый по индексу выбирает столбец 1 и строку 2")]
    public static void TieBreakPicksFirstColumnAndRow()
    {
        var result = new GreedyCoverSolver().Solve(Counterexample);
        Check.Equal(0, result.Steps[0].Column);
        Check.Equal(1, result.Steps[0].Row);
    }

    [Test("жадный: повторный запуск даёт ту же трассу")]
    public static void IsDeterministic()
    {
        var solver = new GreedyCoverSolver();
        var first = solver.Solve(Counterexample);
        var second = solver.Solve(Counterexample);
        Check.SequenceEqual(first.SelectedRows, second.SelectedRows);
        Check.SequenceEqual(first.Steps.Select(s => s.Row), second.Steps.Select(s => s.Row));
        Check.SequenceEqual(first.Steps.Select(s => s.Column), second.Steps.Select(s => s.Column));
    }

    [Test("жадный: политика LastIndex меняет выбор при равенстве")]
    public static void LastIndexTieBreakChangesChoice()
    {
        var first = new GreedyCoverSolver().Solve(Counterexample, new SolverOptions { TieBreak = EqualityTieBreak.FirstIndex });
        var last = new GreedyCoverSolver().Solve(Counterexample, new SolverOptions { TieBreak = EqualityTieBreak.LastIndex });
        Check.False(first.Steps[0].Column == last.Steps[0].Column);
    }

    [Test("жадный: столбец без единиц — покрытия нет")]
    public static void EmptyColumnReportsNoCoverage()
    {
        var matrix = CoverageMatrix.FromBools(new[,] { { true, false }, { false, false } });
        var result = new GreedyCoverSolver().Solve(matrix);
        Check.Equal(CoverageStatus.NoCoverage, result.Status);
        Check.SequenceEqual(new[] { 1 }, result.UncoveredColumns);
    }

    [Test("жадный: каждая строка трассы увеличивает покрытие")]
    public static void StepsAlwaysProgress()
    {
        var result = new GreedyCoverSolver().Solve(Counterexample);
        int previousRemaining = Counterexample.Columns;
        foreach (CoverageStep step in result.Steps)
        {
            Check.True(step.Gain > 0);
            Check.Equal(step.Gain, step.NewlyCoveredColumns.Count);
            Check.Equal(previousRemaining - step.Gain, step.RemainingColumns);
            previousRemaining = step.RemainingColumns;
        }

        Check.Equal(0, previousRemaining);
    }
}
