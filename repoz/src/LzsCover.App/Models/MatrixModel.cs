namespace LzsCover.App.Models;

using LzsCover.Core.Domain;

/// <summary>Mutable editable matrix owned by the view model; the grid renders it directly.</summary>
public sealed class MatrixModel
{
    private bool[,] _cells;

    public MatrixModel(int rows, int columns)
    {
        _cells = new bool[rows, columns];
    }

    public event EventHandler? Changed;

    public int Rows => _cells.GetLength(0);

    public int Columns => _cells.GetLength(1);

    public bool this[int row, int column]
    {
        get => _cells[row, column];
        set
        {
            if (_cells[row, column] == value)
            {
                return;
            }

            _cells[row, column] = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Toggle(int row, int column) => this[row, column] = !this[row, column];

    public void Resize(int rows, int columns)
    {
        if (rows == Rows && columns == Columns)
        {
            return;
        }

        var next = new bool[rows, columns];
        int copyRows = Math.Min(rows, Rows);
        int copyColumns = Math.Min(columns, Columns);
        for (int r = 0; r < copyRows; r++)
        {
            for (int c = 0; c < copyColumns; c++)
            {
                next[r, c] = _cells[r, c];
            }
        }

        _cells = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        bool any = false;
        foreach (bool cell in _cells)
        {
            if (cell)
            {
                any = true;
                break;
            }
        }

        if (!any)
        {
            return;
        }

        _cells = new bool[Rows, Columns];
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Load(CoverageMatrix matrix)
    {
        var next = new bool[matrix.Rows, matrix.Columns];
        for (int r = 0; r < matrix.Rows; r++)
        {
            for (int c = 0; c < matrix.Columns; c++)
            {
                next[r, c] = matrix[r, c];
            }
        }

        _cells = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public CoverageMatrix ToMatrix() => CoverageMatrix.FromBools(_cells);
}
