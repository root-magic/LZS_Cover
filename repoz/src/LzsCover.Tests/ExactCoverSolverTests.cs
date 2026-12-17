namespace LzsCover.Tests;

using LzsCover.Core.Algorithms;
using LzsCover.Core.Domain;
using LzsCover.Core.SelfTest;
using LzsCover.Core.Validation;

internal static class ExactCoverSolverTests
{
    private static readonly CoverageMatrix Counterexample = SelfTestRunner.Counterexample5x7;

    [Test("точный: контрпример 5×7 даёт минимум 2 (строки 3 и 4)")]
    public static void CounterexampleIsOptimal()
    {
        var result = new ExactCoverSolver().Solve(Counterexample);
        Check.Equal(CoverageStatus.ProvenOptimal, result.Status);
        Check.Equal(2, result.SolutionSize);
        Check.SequenceEqual(new[] { 2, 3 }, result.GetSortedRows());
        Check.True(CoverageValidator.Validate(Counterexample, result.SelectedRows).IsValid);
    }

    [Test("точный: результат не хуже жадного и всегда валиден")]
    public static void NeverWorseThanGreedy()
    {
        var random = new Random(7);
        var exact = new ExactCoverSolver();
        var greedy = new GreedyCoverSolver();
        for (int i = 0; i < 60; i++)
        {
            int rows = random.Next(2, 14);
            int columns = random.Next(2, 18);
            var matrix = MatrixGenerator.GenerateRandom(rows, columns, 0.3, random.Next(1, 100000));
            var exactResult = exact.Solve(matrix);
            var greedyResult = greedy.Solve(matrix);
            Check.True(exactResult.SolutionSize <= greedyResult.SolutionSize);
            Check.True(CoverageValidator.Validate(matrix, exactResult.SelectedRows).IsValid);
        }
    }

    [Test("точный: совпадает с полным перебором на 200 случайных матрицах")]
    public static void MatchesBruteForce()
    {
        var random = new Random(20260101);
        var exact = new ExactCoverSolver();
        var brute = new BruteForceCoverSolver();
        for (int i = 0; i < 200; i++)
        {
            int rows = random.Next(1, 11);
            int columns = random.Next(1, 11);
            var matrix = MatrixGenerator.GenerateRandom(rows, columns, 0.15 + (random.NextDouble() * 0.7), random.Next(1, 1_000_000));
            var exactResult = exact.Solve(matrix);
            var bruteResult = brute.Solve(matrix);
            Check.Equal(bruteResult.SolutionSize, exactResult.SolutionSize, $"размер #{i}");
            Check.Equal(CoverageStatus.ProvenOptimal, exactResult.Status, $"статус #{i}");
        }
    }

    [Test("точный: дубли и доминируемые строки не влияют на минимум")]
    public static void PreprocessingPreservesMinimum()
    {
        var matrix = CoverageMatrix.FromBools(new[,]
        {
            { true, true, false },
            { true, true, true },
            { true, true, false },
            { false, false, false },
        });

        var withReduction = new ExactCoverSolver().Solve(matrix, new SolverOptions { UsePreprocessing = true });
        var withoutReduction = new ExactCoverSolver().Solve(matrix, new SolverOptions { UsePreprocessing = false });
        Check.Equal(1, withReduction.SolutionSize);
        Check.Equal(withReduction.SolutionSize, withoutReduction.SolutionSize);
        Check.Equal(1, withReduction.SelectedRows[0]);
    }

    [Test("точный: 64 столбца обрабатываются без переполнения сдвига")]
    public static void HandlesFullWidth64()
    {
        var cells = new bool[2, 64];
        for (int c = 0; c < 64; c++)
        {
            cells[0, c] = true;
        }

        cells[1, 0] = true;
        var matrix = CoverageMatrix.FromBools(cells);
        var result = new ExactCoverSolver().Solve(matrix);
        Check.Equal(CoverageStatus.ProvenOptimal, result.Status);
        Check.Equal(1, result.SolutionSize);
        Check.Equal(0, result.SelectedRows[0]);
        Check.Equal(64, result.CoveredColumns.Count);
    }

    [Test("точный: 32 независимых столбца требуют 32 строк")]
    public static void IdentityMatrixNeedsEveryRow()
    {
        var cells = new bool[32, 32];
        for (int i = 0; i < 32; i++)
        {
            cells[i, i] = true;
        }

        var matrix = CoverageMatrix.FromBools(cells);
        var result = new ExactCoverSolver().Solve(matrix);
        Check.Equal(CoverageStatus.ProvenOptimal, result.Status);
        Check.Equal(32, result.SolutionSize);
    }

    [Test("точный: пустой обязательный столбец даёт NoCoverage")]
    public static void EmptyColumnIsNoCoverage()
    {
        var matrix = CoverageMatrix.FromBools(new[,] { { true, false }, { true, false } });
        var result = new ExactCoverSolver().Solve(matrix);
        Check.Equal(CoverageStatus.NoCoverage, result.Status);
        Check.SequenceEqual(new[] { 1 }, result.UncoveredColumns);
    }

    [Test("точный: лимит узлов возвращает лучшее решение без ложного оптимума")]
    public static void NodeLimitIsReported()
    {
        var matrix = MatrixGenerator.GenerateRandom(18, 30, 0.2, 4242);
        var result = new ExactCoverSolver().Solve(matrix, new SolverOptions { NodeLimit = 1 });
        Check.Equal(CoverageStatus.LimitReached, result.Status);
        Check.False(result.IsOptimal);
        Check.True(result.SolutionSize > 0);
        Check.True(CoverageValidator.Validate(matrix, result.SelectedRows).IsValid);
    }

    [Test("точный: CollectTrace записывает узлы, отсечения и лучшее решение")]
    public static void TraceIsRecorded()
    {
        var result = new ExactCoverSolver().Solve(Counterexample, new SolverOptions { CollectTrace = true });
        Check.True(result.ExactTrace.Count >= 4);
        Check.True(result.ExactTrace.Any(e => e.Kind == ExactEventKind.Enter));
        Check.True(result.ExactTrace.Any(e => e.Kind == ExactEventKind.Best));
        Check.True(result.ExactTrace.Any(e => e.Kind == ExactEventKind.Prune && e.Reason == "лист"));
        var root = result.ExactTrace.First(e => e.Kind == ExactEventKind.Enter);
        Check.Equal(-1, root.ParentId);
    }

    [Test("точный: по умолчанию трасса не пишется")]
    public static void TraceIsOptional()
    {
        var result = new ExactCoverSolver().Solve(Counterexample);
        Check.Equal(0, result.ExactTrace.Count);
    }

    [Test("точный: трасса ограничивается MaxTraceEvents")]
    public static void TraceIsCapped()
    {
        var result = new ExactCoverSolver().Solve(
            Counterexample,
            new SolverOptions { CollectTrace = true, MaxTraceEvents = 2 });
        Check.True(result.ExactTrace.Count <= 2);
        Check.True(result.TraceTruncated);
    }

    [Test("точный: отмена до старта возвращает Cancelled")]
    public static void CancellationBeforeStart()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var result = new ExactCoverSolver().Solve(Counterexample, new SolverOptions(), source.Token);
        Check.Equal(CoverageStatus.Cancelled, result.Status);
        Check.False(result.IsOptimal);
        Check.True(CoverageValidator.Validate(Counterexample, result.SelectedRows).IsValid);
    }
}
