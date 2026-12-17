namespace LzsCover.Core.IO;

using LzsCover.Core.Domain;

/// <summary>Position of a parse error: one-based line and character column.</summary>
public sealed record MatrixParseError(int Line, int Column, string Message);

/// <summary>Either a parsed matrix or a positioned error, never both.</summary>
public sealed class MatrixParseResult
{
    private MatrixParseResult(CoverageMatrix? matrix, MatrixParseError? error)
    {
        Matrix = matrix;
        Error = error;
    }

    public CoverageMatrix? Matrix { get; }

    public MatrixParseError? Error { get; }

    public bool Success => Matrix is not null;

    public static MatrixParseResult Ok(CoverageMatrix matrix) => new(matrix, null);

    public static MatrixParseResult Fail(int line, int column, string message) =>
        new(null, new MatrixParseError(line, column, message));
}

/// <summary>
/// Parser for the plain 0/1 matrix format: one row per line, equal lengths,
/// optional spaces, tabs, commas and semicolons as separators, and lines
/// starting with <c>#</c> or <c>//</c> treated as comments.
/// </summary>
public static class MatrixTextParser
{
    public static MatrixParseResult Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return MatrixParseResult.Fail(1, 1, "Ввод пуст: нужна хотя бы одна строка из 0 и 1.");
        }

        string normalized = text.TrimStart('\uFEFF')
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

        string[] lines = normalized.Split('\n');
        var bits = new List<bool>();
        int width = -1;
        int dataRows = 0;

        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            int lineNumber = lineIndex + 1;
            string line = lines[lineIndex].Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            var rowBits = new List<bool>();
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                switch (ch)
                {
                    case '0':
                        rowBits.Add(false);
                        break;
                    case '1':
                        rowBits.Add(true);
                        break;
                    case ' ':
                    case '\t':
                    case ',':
                    case ';':
                        break;
                    case '.':
                        return MatrixParseResult.Fail(
                            lineNumber,
                            i + 1,
                            "Точка недопустима: используйте только 0 и 1 без десятичных разделителей.");
                    default:
                        return MatrixParseResult.Fail(
                            lineNumber,
                            i + 1,
                            $"Недопустимый символ '{ch}': разрешены только 0, 1 и разделители.");
                }
            }

            if (rowBits.Count == 0)
            {
                return MatrixParseResult.Fail(lineNumber, 1, "Строка не содержит ни одного бита.");
            }

            if (width < 0)
            {
                width = rowBits.Count;
                if (width > CoverageMatrix.MaxColumns)
                {
                    return MatrixParseResult.Fail(
                        lineNumber,
                        CoverageMatrix.MaxColumns + 1,
                        $"Слишком много столбцов: {width}, предел {CoverageMatrix.MaxColumns}.");
                }
            }
            else if (rowBits.Count != width)
            {
                return MatrixParseResult.Fail(
                    lineNumber,
                    Math.Min(width, rowBits.Count) + 1,
                    $"Разная длина строк: ожидалось {width} столбцов, получено {rowBits.Count}.");
            }

            dataRows++;
            if (dataRows > CoverageMatrix.MaxRows)
            {
                return MatrixParseResult.Fail(
                    lineNumber,
                    1,
                    $"Слишком много строк: {dataRows}, предел {CoverageMatrix.MaxRows}.");
            }

            bits.AddRange(rowBits);
        }

        if (width < 0 || dataRows == 0)
        {
            return MatrixParseResult.Fail(1, 1, "Не найдено ни одной строки с битами.");
        }

        var cells = new bool[dataRows, width];
        for (int r = 0; r < dataRows; r++)
        {
            for (int c = 0; c < width; c++)
            {
                cells[r, c] = bits[(r * width) + c];
            }
        }

        return MatrixParseResult.Ok(CoverageMatrix.FromBools(cells));
    }
}
