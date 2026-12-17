namespace LzsCover.Core.Domain;

/// <summary>
/// Immutable binary coverage matrix: rows are cover elements (implicants),
/// columns are requirements (minterms). A set bit means "row covers column".
/// </summary>
/// <remarks>
/// Column bit <c>j</c> lives in bit <c>j</c> of <see cref="RowMask"/>; the
/// supported limits (32 rows x 64 columns) keep one row in a <see cref="ulong"/>.
/// </remarks>
public sealed class CoverageMatrix
{
    public const int MaxRows = 32;
    public const int MaxColumns = 64;

    private readonly ulong[] _rowMasks;

    private CoverageMatrix(int rows, int columns, ulong[] rowMasks)
    {
        Rows = rows;
        Columns = columns;
        _rowMasks = rowMasks;
    }

    public int Rows { get; }

    public int Columns { get; }

    public bool this[int row, int column] => ((_rowMasks[row] >> column) & 1UL) != 0;

    /// <summary>All-ones mask for the active column count (safe for 64 columns).</summary>
    public ulong FullMask => Columns >= 64 ? ulong.MaxValue : (1UL << Columns) - 1UL;

    public static CoverageMatrix CreateEmpty(int rows, int columns)
    {
        ValidateDimensions(rows, columns);
        return new CoverageMatrix(rows, columns, new ulong[rows]);
    }

    public static CoverageMatrix FromBools(bool[,] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        int rows = cells.GetLength(0);
        int columns = cells.GetLength(1);
        ValidateDimensions(rows, columns);

        var masks = new ulong[rows];
        for (int r = 0; r < rows; r++)
        {
            ulong mask = 0;
            for (int c = 0; c < columns; c++)
            {
                if (cells[r, c])
                {
                    mask |= 1UL << c;
                }
            }

            masks[r] = mask;
        }

        return new CoverageMatrix(rows, columns, masks);
    }

    public static CoverageMatrix FromRowMasks(IEnumerable<ulong> rowMasks, int rows, int columns)
    {
        ValidateDimensions(rows, columns);
        ArgumentNullException.ThrowIfNull(rowMasks);

        var masks = rowMasks.ToArray();
        if (masks.Length != rows)
        {
            throw new ArgumentException($"Expected {rows} row masks, got {masks.Length}.", nameof(rowMasks));
        }

        ulong full = columns >= 64 ? ulong.MaxValue : (1UL << columns) - 1UL;
        for (int i = 0; i < masks.Length; i++)
        {
            masks[i] &= full;
        }

        return new CoverageMatrix(rows, columns, masks);
    }

    public ulong RowMask(int row)
    {
        if ((uint)row >= (uint)Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        return _rowMasks[row];
    }

    public bool[] GetRow(int row)
    {
        var result = new bool[Columns];
        ulong mask = RowMask(row);
        for (int c = 0; c < Columns; c++)
        {
            result[c] = ((mask >> c) & 1UL) != 0;
        }

        return result;
    }

    public CoverageMatrix WithCell(int row, int column, bool value)
    {
        if ((uint)row >= (uint)Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        if ((uint)column >= (uint)Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        var copy = (ulong[])_rowMasks.Clone();
        if (value)
        {
            copy[row] |= 1UL << column;
        }
        else
        {
            copy[row] &= ~(1UL << column);
        }

        return new CoverageMatrix(Rows, Columns, copy);
    }

    /// <summary>Columns that no row covers; a required column here makes coverage impossible.</summary>
    public IReadOnlyList<int> FindEmptyColumns()
    {
        var empty = new List<int>();
        for (int c = 0; c < Columns; c++)
        {
            ulong bit = 1UL << c;
            bool covered = false;
            for (int r = 0; r < Rows; r++)
            {
                if ((_rowMasks[r] & bit) != 0)
                {
                    covered = true;
                    break;
                }
            }

            if (!covered)
            {
                empty.Add(c);
            }
        }

        return empty;
    }

    /// <summary>Columns covered by the union of the given rows (original zero-based indices).</summary>
    public IReadOnlyList<int> CoveredColumns(IEnumerable<int> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        ulong union = 0;
        foreach (int row in rows)
        {
            if ((uint)row >= (uint)Rows)
            {
                throw new ArgumentOutOfRangeException(nameof(rows), $"Row index {row} is outside 0..{Rows - 1}.");
            }

            union |= _rowMasks[row];
        }

        var covered = new List<int>();
        for (int c = 0; c < Columns; c++)
        {
            if (((union >> c) & 1UL) != 0)
            {
                covered.Add(c);
            }
        }

        return covered;
    }

    public int[] CountOnesPerColumn()
    {
        var counts = new int[Columns];
        for (int r = 0; r < Rows; r++)
        {
            ulong mask = _rowMasks[r];
            for (int c = 0; c < Columns; c++)
            {
                if (((mask >> c) & 1UL) != 0)
                {
                    counts[c]++;
                }
            }
        }

        return counts;
    }

    public string[] ToBitStrings()
    {
        var rows = new string[Rows];
        for (int r = 0; r < Rows; r++)
        {
            var chars = new char[Columns];
            for (int c = 0; c < Columns; c++)
            {
                chars[c] = ((_rowMasks[r] >> c) & 1UL) != 0 ? '1' : '0';
            }

            rows[r] = new string(chars);
        }

        return rows;
    }

    private static void ValidateDimensions(int rows, int columns)
    {
        if (rows < 1 || rows > MaxRows)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rows),
                rows,
                $"Число строк должно быть от 1 до {MaxRows}.");
        }

        if (columns < 1 || columns > MaxColumns)
        {
            throw new ArgumentOutOfRangeException(
                nameof(columns),
                columns,
                $"Число столбцов должно быть от 1 до {MaxColumns}.");
        }
    }
}
