namespace LzsCover.Core.SelfTest;

using System.Diagnostics;
using LzsCover.Core.Algorithms;
using LzsCover.Core.Domain;
using LzsCover.Core.IO;
using LzsCover.Core.Validation;

/// <summary>
/// Built-in regression corpus (specification F-11 and acceptance A-01..A-06).
/// Runs quickly enough to be invoked from the application's "Самопроверка" command.
/// </summary>
public static class SelfTestRunner
{
    /// <summary>The 5x7 counterexample from the specification, section 3.1.</summary>
    public static CoverageMatrix Counterexample5x7 { get; } = CoverageMatrix.FromBools(new[,]
    {
        { false, true, true, false, false, true, true },
        { true, true, false, true, false, false, true },
        { false, true, false, false, true, true, true },
        { true, true, true, true, false, false, false },
        { false, true, false, true, true, true, false },
    });

    public static SelfTestReport Run()
    {
        var stopwatch = Stopwatch.StartNew();
        var results = new List<SelfTestResult>
        {
            RunCase("Контрпример 5×7: точный минимум = 2 (строки 3, 4)", CounterexampleExact),
            RunCase("Контрпример 5×7: жадный метод даёт допустимое покрытие из 3 строк", CounterexampleGreedy),
            RunCase("Пустой обязательный столбец: покрытия нет в обоих режимах", EmptyColumn),
            RunCase("Одна строка покрывает всё: минимум = 1", SingleFullRow),
            RunCase("Дубли строк не ломают точный поиск", DuplicateRows),
            RunCase("Случайные матрицы: точный поиск совпадает с полным перебором", RandomAgainstBruteForce),
            RunCase("Жадный метод детерминирован при повторе", GreedyIsDeterministic),
            RunCase("Импорт и экспорт матрицы сохраняют все биты", ParserRoundTrip),
            RunCase("Парсер сообщает номер строки при разной длине", ParserReportsBadLine),
            RunCase("Валидатор независимо обнаруживает непокрытый столбец", ValidatorCatchesGap),
            RunCase("Отмена точного поиска возвращает статус «отменено»", CancellationIsReported),
        };

        stopwatch.Stop();
        return new SelfTestReport(results, stopwatch.ElapsedMilliseconds);
    }

    private static SelfTestResult RunCase(string name, Action scenario)
    {
        try
        {
            scenario();
            return new SelfTestResult(name, true, "ok");
        }
        catch (Exception error)
        {
            return new SelfTestResult(name, false, error.Message);
        }
    }

    private static void CounterexampleExact()
    {
        var result = new ExactCoverSolver().Solve(Counterexample5x7);
        Equal(CoverageStatus.ProvenOptimal, result.Status, "статус");
        Equal(2, result.SolutionSize, "размер решения");
        SequenceEqual(new[] { 2, 3 }, result.GetSortedRows(), "выбранные строки");
        True(CoverageValidator.Validate(Counterexample5x7, result.SelectedRows).IsValid, "валидатор");
    }

    private static void CounterexampleGreedy()
    {
        var result = new GreedyCoverSolver().Solve(Counterexample5x7);
        Equal(CoverageStatus.Feasible, result.Status, "статус");
        True(result.SolutionSize >= 2, "жадное покрытие не может быть меньше минимума");
        True(CoverageValidator.Validate(Counterexample5x7, result.SelectedRows).IsValid, "валидатор");
        Equal(3, result.Steps.Count, "число шагов трассы");
    }

    private static void EmptyColumn()
    {
        var matrix = CoverageMatrix.FromBools(new[,] { { true, false }, { false, false } });
        Equal(CoverageStatus.NoCoverage, new GreedyCoverSolver().Solve(matrix).Status, "жадный");
        Equal(CoverageStatus.NoCoverage, new ExactCoverSolver().Solve(matrix).Status, "точный");
    }

    private static void SingleFullRow()
    {
        var matrix = CoverageMatrix.FromBools(new[,] { { true, true, true }, { false, false, true } });
        var result = new ExactCoverSolver().Solve(matrix);
        Equal(CoverageStatus.ProvenOptimal, result.Status, "статус");
        Equal(1, result.SolutionSize, "размер");
        Equal(0, result.SelectedRows[0], "строка");
    }

    private static void DuplicateRows()
    {
        var matrix = CoverageMatrix.FromBools(new[,]
        {
            { true, true },
            { true, true },
            { false, false },
        });
        var result = new ExactCoverSolver().Solve(matrix);
        Equal(CoverageStatus.ProvenOptimal, result.Status, "статус");
        Equal(1, result.SolutionSize, "размер");
        True(CoverageValidator.Validate(matrix, result.SelectedRows).IsValid, "валидатор");
    }

    private static void RandomAgainstBruteForce()
    {
        var random = new Random(20260315);
        var exact = new ExactCoverSolver();
        var brute = new BruteForceCoverSolver();
        for (int i = 0; i < 120; i++)
        {
            int rows = random.Next(1, 9);
            int columns = random.Next(1, 9);
            double density = 0.2 + (random.NextDouble() * 0.6);
            var matrix = MatrixGenerator.GenerateRandom(rows, columns, density, random.Next(1, 1_000_000));
            var exactResult = exact.Solve(matrix);
            var bruteResult = brute.Solve(matrix);
            Equal(BitCount(bruteResult), BitCount(exactResult), $"размер на матрице {rows}×{columns} #{i}");
            True(CoverageValidator.Validate(matrix, exactResult.SelectedRows).IsValid, $"валидатор #{i}");
        }
    }

    private static void GreedyIsDeterministic()
    {
        var solver = new GreedyCoverSolver();
        for (int seed = 1; seed <= 15; seed++)
        {
            var matrix = MatrixGenerator.GenerateRandom(6, 9, 0.4, seed);
            var first = solver.Solve(matrix);
            var second = solver.Solve(matrix);
            SequenceEqual(first.SelectedRows.ToArray(), second.SelectedRows.ToArray(), $"строки, seed {seed}");
            SequenceEqual(
                first.Steps.Select(s => s.Row).ToArray(),
                second.Steps.Select(s => s.Row).ToArray(),
                $"трасса, seed {seed}");
        }
    }

    private static void ParserRoundTrip()
    {
        string text = MatrixTextWriter.WriteMatrix(Counterexample5x7);
        var parsed = MatrixTextParser.Parse(text);
        True(parsed.Success, parsed.Error?.Message ?? "парсер");
        var matrix = parsed.Matrix!;
        Equal(Counterexample5x7.Rows, matrix.Rows, "строки");
        Equal(Counterexample5x7.Columns, matrix.Columns, "столбцы");
        for (int r = 0; r < matrix.Rows; r++)
        {
            for (int c = 0; c < matrix.Columns; c++)
            {
                Equal(Counterexample5x7[r, c], matrix[r, c], $"бит {r},{c}");
            }
        }
    }

    private static void ParserReportsBadLine()
    {
        var parsed = MatrixTextParser.Parse("0110\n011\n");
        True(!parsed.Success, "ожидалась ошибка");
        Equal(2, parsed.Error!.Line, "номер строки");
    }

    private static void ValidatorCatchesGap()
    {
        var validation = CoverageValidator.Validate(Counterexample5x7, new[] { 0 });
        True(!validation.IsValid, "покрытие одной строкой неполное");
        True(validation.UncoveredColumns.Count > 0, "должны быть непокрытые столбцы");
    }

    private static void CancellationIsReported()
    {
        var matrix = MatrixGenerator.GenerateRandom(12, 24, 0.25, 42, ensureCoverable: false);
        using var source = new CancellationTokenSource();
        source.Cancel();
        var result = new ExactCoverSolver().Solve(matrix, new SolverOptions(), source.Token);
        Equal(CoverageStatus.Cancelled, result.Status, "статус");
    }

    private static int BitCount(CoverageResult result) => result.Status == CoverageStatus.NoCoverage
        ? int.MaxValue
        : result.SolutionSize;

    private static void Equal<T>(T expected, T actual, string what)
        where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{what}: ожидалось {expected}, получено {actual}.");
        }
    }

    private static void SequenceEqual(int[] expected, IReadOnlyList<int> actual, string what)
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException(
                $"{what}: ожидалось [{string.Join(", ", expected)}], получено [{string.Join(", ", actual)}].");
        }
    }

    private static void True(bool condition, string what)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"проверка не прошла: {what}.");
        }
    }
}
