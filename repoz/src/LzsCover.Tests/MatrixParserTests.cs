namespace LzsCover.Tests;

using LzsCover.Core.Domain;
using LzsCover.Core.IO;

internal static class MatrixParserTests
{
    [Test("парсер: пробелы, запятые и комментарии допускаются")]
    public static void AcceptsSeparatorsAndComments()
    {
        var parsed = MatrixTextParser.Parse("# пример\n0 1,1;0\n1\t0 1 1\n");
        Check.True(parsed.Success, parsed.Error?.Message ?? "парсер");
        Check.Equal(2, parsed.Matrix!.Rows);
        Check.Equal(4, parsed.Matrix.Columns);
        Check.False(parsed.Matrix[0, 0]);
        Check.True(parsed.Matrix[1, 3]);
    }

    [Test("парсер: BOM в начале файла не мешает")]
    public static void HandlesBom()
    {
        var parsed = MatrixTextParser.Parse("\uFEFF0110\n1001\n");
        Check.True(parsed.Success);
        Check.Equal(2, parsed.Matrix!.Rows);
    }

    [Test("парсер: ошибка сообщает строку и символ")]
    public static void ReportsSymbolPosition()
    {
        var parsed = MatrixTextParser.Parse("0110\n01x0\n");
        Check.False(parsed.Success);
        Check.Equal(2, parsed.Error!.Line);
        Check.Equal(3, parsed.Error.Column);
        Check.True(parsed.Error.Message.Contains('x', StringComparison.Ordinal));
    }

    [Test("парсер: разная длина строк — ошибка с номером строки")]
    public static void ReportsUnequalLength()
    {
        var parsed = MatrixTextParser.Parse("0110\n100\n");
        Check.False(parsed.Success);
        Check.Equal(2, parsed.Error!.Line);
        Check.Equal(4, parsed.Error.Column);
    }

    [Test("парсер: пустой ввод отклоняется")]
    public static void RejectsEmptyInput()
    {
        Check.False(MatrixTextParser.Parse("   \n\n").Success);
        Check.False(MatrixTextParser.Parse(null).Success);
    }

    [Test("парсер: число строк ограничено 32")]
    public static void RejectsTooManyRows()
    {
        string text = string.Join('\n', Enumerable.Repeat("01", 33));
        var parsed = MatrixTextParser.Parse(text);
        Check.False(parsed.Success);
        Check.True(parsed.Error!.Message.Contains("32", StringComparison.Ordinal));
    }

    [Test("парсер: число столбцов ограничено 64")]
    public static void RejectsTooManyColumns()
    {
        var parsed = MatrixTextParser.Parse(new string('1', 65));
        Check.False(parsed.Success);
        Check.True(parsed.Error!.Message.Contains("64", StringComparison.Ordinal));
    }

    [Test("writer: обратный разбор сохраняет матрицу")]
    public static void WriterRoundTrips()
    {
        var matrix = CoverageMatrix.FromBools(new[,]
        {
            { true, false, true },
            { false, true, false },
        });
        var parsed = MatrixTextParser.Parse(MatrixTextWriter.WriteMatrix(matrix));
        Check.True(parsed.Success);
        Check.Equal(matrix.Rows, parsed.Matrix!.Rows);
        Check.Equal(matrix.Columns, parsed.Matrix.Columns);
        for (int r = 0; r < matrix.Rows; r++)
        {
            for (int c = 0; c < matrix.Columns; c++)
            {
                Check.Equal(matrix[r, c], parsed.Matrix[r, c], $"бит {r},{c}");
            }
        }
    }
}
