namespace LzsCover.Tests;

using LzsCover.Core.Algorithms;
using LzsCover.Core.Domain;
using LzsCover.Core.IO;
using LzsCover.Core.SelfTest;
using LzsCover.Core.Validation;

/// <summary>One test per acceptance criterion from specification section 12.</summary>
internal static class AcceptanceTests
{
    [Test("A-01: контрпример — жадный валиден, точный даёт {3,4} и доказанный оптимум")]
    public static void A01_Counterexample()
    {
        var matrix = SelfTestRunner.Counterexample5x7;
        var greedy = new GreedyCoverSolver().Solve(matrix);
        Check.True(CoverageValidator.Validate(matrix, greedy.SelectedRows).IsValid);

        var exact = new ExactCoverSolver().Solve(matrix);
        Check.Equal(2, exact.SolutionSize);
        Check.SequenceEqual(new[] { 2, 3 }, exact.GetSortedRows());
        Check.True(exact.IsOptimal);
    }

    [Test("A-02: точный решатель совпадает с полным перебором")]
    public static void A02_MatchesBruteForce()
    {
        var random = new Random(99);
        var exact = new ExactCoverSolver();
        var brute = new BruteForceCoverSolver();
        for (int i = 0; i < 80; i++)
        {
            var matrix = MatrixGenerator.GenerateRandom(
                random.Next(1, 10),
                random.Next(1, 10),
                0.3,
                random.Next(1, 100000));
            Check.Equal(brute.Solve(matrix).SolutionSize, exact.Solve(matrix).SolutionSize, $"#{i}");
        }
    }

    [Test("A-03: пустой обязательный столбец — NoCoverage без зависания")]
    public static void A03_EmptyColumn()
    {
        var matrix = CoverageMatrix.FromBools(new[,] { { true, false, true } });
        Check.Equal(CoverageStatus.NoCoverage, new GreedyCoverSolver().Solve(matrix).Status);
        Check.Equal(CoverageStatus.NoCoverage, new ExactCoverSolver().Solve(matrix).Status);
    }

    [Test("A-04: результат каждого режима проходит независимый валидатор")]
    public static void A04_Validator()
    {
        var matrix = MatrixGenerator.GenerateRandom(10, 16, 0.25, 123);
        foreach (CoverageResult result in new CoverageResult[]
                 {
                     new GreedyCoverSolver().Solve(matrix),
                     new ExactCoverSolver().Solve(matrix),
                 })
        {
            Check.True(CoverageValidator.Validate(matrix, result.SelectedRows).IsValid);
        }
    }

    [Test("A-05: правила равенств детерминированы")]
    public static void A05_Determinism()
    {
        var matrix = MatrixGenerator.GenerateRandom(8, 12, 0.4, 5);
        var solver = new GreedyCoverSolver();
        var first = solver.Solve(matrix);
        var second = solver.Solve(matrix);
        Check.SequenceEqual(first.SelectedRows, second.SelectedRows);
        Check.SequenceEqual(first.Steps.Select(s => s.Row), second.Steps.Select(s => s.Row));
    }

    [Test("A-06: случайная матрица воспроизводится по seed")]
    public static void A06_SeedReproducibility()
    {
        var first = MatrixGenerator.GenerateRandom(7, 9, 0.35, 424242);
        var second = MatrixGenerator.GenerateRandom(7, 9, 0.35, 424242);
        Check.SequenceEqual(first.ToBitStrings(), second.ToBitStrings());
    }

    [Test("A-07: импорт/экспорт сохраняет размеры и биты")]
    public static void A07_RoundTrip()
    {
        var matrix = MatrixGenerator.GenerateRandom(6, 11, 0.45, 777);
        var parsed = MatrixTextParser.Parse(MatrixTextWriter.WriteMatrix(matrix));
        Check.True(parsed.Success);
        Check.SequenceEqual(matrix.ToBitStrings(), parsed.Matrix!.ToBitStrings());
    }

    [Test("A-07b: невалидный импорт возвращает ошибку и не создаёт матрицу")]
    public static void A07b_InvalidImport()
    {
        var parsed = MatrixTextParser.Parse("0101\n0x01\n");
        Check.False(parsed.Success);
        Check.True(parsed.Matrix is null);
        Check.Equal(2, parsed.Error!.Line);
    }

    [Test("A-08: отмена и лимит не помечают решение оптимальным")]
    public static void A08_CancelAndLimit()
    {
        var matrix = MatrixGenerator.GenerateRandom(16, 28, 0.2, 2024);
        using var source = new CancellationTokenSource();
        source.Cancel();
        var cancelled = new ExactCoverSolver().Solve(matrix, new SolverOptions(), source.Token);
        Check.False(cancelled.IsOptimal);

        var limited = new ExactCoverSolver().Solve(matrix, new SolverOptions { NodeLimit = 1 });
        Check.False(limited.IsOptimal);
        Check.Equal(CoverageStatus.LimitReached, limited.Status);
    }

    [Test("A-09: размер решения и доказанность минимума — независимые признаки")]
    public static void A09_SizeAndProofAreSeparate()
    {
        var matrix = SelfTestRunner.Counterexample5x7;
        var greedy = new GreedyCoverSolver().Solve(matrix);
        Check.Equal(3, greedy.SolutionSize);
        Check.False(greedy.IsOptimal);

        var exact = new ExactCoverSolver().Solve(matrix);
        Check.Equal(2, exact.SolutionSize);
        Check.True(exact.IsOptimal);
    }
}
