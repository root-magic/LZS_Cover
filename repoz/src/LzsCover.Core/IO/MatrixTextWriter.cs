namespace LzsCover.Core.IO;

using System.Globalization;
using System.Text;
using LzsCover.Core.Domain;

/// <summary>Writes the matrix and solver reports as readable TXT or delimited CSV.</summary>
public static class MatrixTextWriter
{
    public static string WriteMatrix(CoverageMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        var builder = new StringBuilder();
        foreach (string row in matrix.ToBitStrings())
        {
            builder.AppendLine(row);
        }

        return builder.ToString();
    }

    public static string WriteReport(
        CoverageMatrix matrix,
        CoverageResult result,
        DateTimeOffset? generatedAt = null)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        ArgumentNullException.ThrowIfNull(result);

        var culture = CultureInfo.GetCultureInfo("ru-RU");
        var builder = new StringBuilder();
        builder.AppendLine("LzsCover — покрытие булевой матрицы");
        builder.AppendLine($"Сформировано: {(generatedAt ?? DateTimeOffset.Now).ToString("dd.MM.yyyy HH:mm", culture)}");
        builder.AppendLine($"Метод: {CoverageText.MethodLabel(result.Kind)}");
        builder.AppendLine($"Матрица: {matrix.Rows} × {matrix.Columns}");
        builder.AppendLine();

        builder.AppendLine("Матрица (1 = строка покрывает столбец):");
        builder.Append("      ");
        for (int c = 0; c < matrix.Columns; c++)
        {
            builder.Append((c + 1).ToString(culture).PadLeft(3));
        }

        builder.AppendLine();
        string[] rows = matrix.ToBitStrings();
        for (int r = 0; r < matrix.Rows; r++)
        {
            builder.Append((r + 1).ToString(culture).PadLeft(4)).Append(" |");
            foreach (char bit in rows[r])
            {
                builder.Append(' ').Append(bit).Append(' ');
            }

            builder.AppendLine();
        }

        builder.AppendLine();
        builder.AppendLine($"Итоговые импликанты: {FormatIndices(result.SelectedRows)}");
        builder.AppendLine($"Число строк: {result.SolutionSize}");
        builder.AppendLine($"Покрытые столбцы: {FormatIndices(result.CoveredColumns)}");
        builder.AppendLine($"Непокрытые столбцы: {FormatIndices(result.UncoveredColumns)}");
        builder.AppendLine($"Статус: {CoverageText.StatusLabel(result.Status)}");

        builder.AppendLine($"Время: {result.ElapsedMilliseconds.ToString(culture)} мс");
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            builder.AppendLine($"Примечание: {result.Message}");
        }

        if (result.Steps.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("Трассировка:");
            builder.AppendLine("Шаг  Столбец  Кандидаты  Покрывает  Строка  Осталось  Импликанта");
            foreach (CoverageStep step in result.Steps)
            {
                builder.Append(step.Index.ToString(culture).PadLeft(3)).Append("  ");
                builder.Append((step.Column + 1).ToString(culture).PadLeft(7)).Append("  ");
                builder.Append(step.CandidateCount.ToString(culture).PadLeft(10)).Append("  ");
                builder.Append(step.Gain.ToString(culture).PadLeft(7)).Append("  ");
                builder.Append((step.Row + 1).ToString(culture).PadLeft(6)).Append("  ");
                builder.Append(step.RemainingColumns.ToString(culture).PadLeft(8)).Append("  ");
                builder.AppendLine($"I{step.Row + 1}");
            }
        }
        else
        {
            builder.AppendLine();
            builder.AppendLine("Трассировка: дерево поиска.");
            foreach (var item in result.ExactTrace) builder.AppendLine($"{(item.Kind == ExactEventKind.Best ? "Новое покрытие" : item.Kind == ExactEventKind.Enter ? "Выбор" : item.Reason == "лист" ? "Покрытие" : "Отсечение")}, импликанта {(item.Row < 0 ? "—" : (item.Row + 1).ToString())}, осталось {item.Uncovered}");
        }

        return builder.ToString();
    }

    public static string WriteCsv(CoverageMatrix matrix, CoverageResult result, DateTimeOffset? generatedAt = null)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        ArgumentNullException.ThrowIfNull(result);

        var culture = CultureInfo.GetCultureInfo("ru-RU");
        var builder = new StringBuilder();
        builder.AppendLine("# LzsCover CSV export (разделитель ;)");
        builder.AppendLine($"# generated;{(generatedAt ?? DateTimeOffset.Now).ToString("O", CultureInfo.InvariantCulture)}");
        builder.AppendLine($"# method;{CoverageText.MethodLabel(result.Kind)}");
        builder.AppendLine($"# size;{matrix.Rows};{matrix.Columns}");
        builder.AppendLine($"# status;{CoverageText.StatusLabel(result.Status)}");
        builder.AppendLine($"# selected;{FormatIndices(result.SelectedRows)}");
        builder.AppendLine($"# covered;{FormatIndices(result.CoveredColumns)}");
        builder.AppendLine($"# uncovered;{FormatIndices(result.UncoveredColumns)}");
        builder.AppendLine($"# elapsed_ms;{result.ElapsedMilliseconds.ToString(culture)}");

        string[] rows = matrix.ToBitStrings();
        for (int r = 0; r < rows.Length; r++)
        {
            builder.AppendLine($"# row;{r + 1};{rows[r]}");
        }

        builder.AppendLine("step;column;candidates;gain;row;remaining;selected");
        foreach (CoverageStep step in result.Steps)
        {
            builder.Append(step.Index.ToString(culture)).Append(';')
                .Append((step.Column + 1).ToString(culture)).Append(';')
                .Append(step.CandidateCount.ToString(culture)).Append(';')
                .Append(step.Gain.ToString(culture)).Append(';')
                .Append((step.Row + 1).ToString(culture)).Append(';')
                .Append(step.RemainingColumns.ToString(culture)).Append(';')
                .Append('"').Append(step.Row + 1).Append('"')
                .AppendLine();
        }

        return builder.ToString();
    }

    private static string FormatIndices(IReadOnlyList<int> indices)
    {
        if (indices.Count == 0)
        {
            return "нет";
        }

        var parts = new string[indices.Count];
        for (int i = 0; i < indices.Count; i++)
        {
            parts[i] = (indices[i] + 1).ToString(CultureInfo.GetCultureInfo("ru-RU"));
        }

        return string.Join(", ", parts);
    }
}
