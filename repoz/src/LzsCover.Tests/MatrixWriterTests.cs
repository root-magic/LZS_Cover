namespace LzsCover.Tests;

using LzsCover.Core.Algorithms;
using LzsCover.Core.Domain;
using LzsCover.Core.IO;
using LzsCover.Core.SelfTest;

internal static class MatrixWriterTests
{
    private static readonly CoverageMatrix Counterexample = SelfTestRunner.Counterexample5x7;

    [Test("отчёт TXT содержит матрицу, статус и размер решения")]
    public static void ReportContainsKeySections()
    {
        var result = new ExactCoverSolver().Solve(Counterexample);
        string text = MatrixTextWriter.WriteReport(Counterexample, result, DateTimeOffset.Parse("2026-12-08T21:00:00+03:00"));
        Check.True(text.Contains("Матрица: 5 × 7", StringComparison.Ordinal));
        Check.True(text.Contains("Статус: покрытие найдено", StringComparison.Ordinal));
        Check.True(text.Contains("Число строк: 2", StringComparison.Ordinal));
        Check.True(text.Contains("08.12.2026 21:00", StringComparison.Ordinal));
    }

    [Test("CSV содержит метаданные, матрицу и таблицу шагов")]
    public static void CsvContainsMetadataAndSteps()
    {
        var result = new GreedyCoverSolver().Solve(Counterexample);
        string csv = MatrixTextWriter.WriteCsv(Counterexample, result);
        Check.True(csv.Contains("# method;", StringComparison.Ordinal));
        Check.True(csv.Contains("# row;1;0110011", StringComparison.Ordinal));
        Check.True(csv.Contains("step;column;candidates;gain;row;remaining;selected", StringComparison.Ordinal));
        Check.True(csv.Contains("1;1;2;4;2;3;\"2\"", StringComparison.Ordinal));
    }

    [Test("парсер отклоняет точку как десятичный разделитель")]
    public static void ParserRejectsDot()
    {
        var parsed = MatrixTextParser.Parse("0.1\n");
        Check.False(parsed.Success);
        Check.Equal(1, parsed.Error!.Line);
    }
}
