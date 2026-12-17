namespace LzsCover.Core.Algorithms;

using LzsCover.Core.Domain;

/// <summary>Seeded random matrix generation (specification F-03 / A-06).</summary>
public static class MatrixGenerator
{
    public static CoverageMatrix GenerateRandom(
        int rows,
        int columns,
        double density,
        int seed,
        bool ensureCoverable = true)
    {
        if (density is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(density), density, "Плотность должна быть в диапазоне 0..1.");
        }

        var random = new Random(seed);
        var cells = new bool[rows, columns];
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                cells[r, c] = random.NextDouble() < density;
            }
        }

        if (ensureCoverable)
        {
            // Guarantee no empty required column so the demo matrix always has a solution.
            for (int c = 0; c < columns; c++)
            {
                bool covered = false;
                for (int r = 0; r < rows; r++)
                {
                    if (cells[r, c])
                    {
                        covered = true;
                        break;
                    }
                }

                if (!covered)
                {
                    cells[random.Next(rows), c] = true;
                }
            }
        }

        return CoverageMatrix.FromBools(cells);
    }

    public static int CreateSeed() => Random.Shared.Next(1, 1_000_000);
}
