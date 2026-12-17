namespace LzsCover.Tests;

using LzsCover.Core.Algorithms;

internal static class MatrixGeneratorTests
{
    [Test("генератор: один seed даёт одну матрицу")]
    public static void SeededGenerationIsStable()
    {
        var a = MatrixGenerator.GenerateRandom(5, 9, 0.4, 123456);
        var b = MatrixGenerator.GenerateRandom(5, 9, 0.4, 123456);
        Check.SequenceEqual(a.ToBitStrings(), b.ToBitStrings());
    }

    [Test("генератор: разные seed дают разные матрицы")]
    public static void DifferentSeedsDiffer()
    {
        var a = MatrixGenerator.GenerateRandom(8, 12, 0.5, 1);
        var b = MatrixGenerator.GenerateRandom(8, 12, 0.5, 2);
        Check.False(a.ToBitStrings().SequenceEqual(b.ToBitStrings()));
    }

    [Test("генератор: при ensureCoverable нет пустых столбцов")]
    public static void EnsureCoverableRemovesEmptyColumns()
    {
        for (int seed = 1; seed <= 50; seed++)
        {
            var matrix = MatrixGenerator.GenerateRandom(4, 10, 0.05, seed);
            Check.Equal(0, matrix.FindEmptyColumns().Count, $"seed {seed}");
        }
    }

    [Test("генератор: нулевая плотность без гарантии даёт нулевую матрицу")]
    public static void ZeroDensityProducesZeros()
    {
        var matrix = MatrixGenerator.GenerateRandom(3, 4, 0, 42, ensureCoverable: false);
        Check.True(matrix.ToBitStrings().All(row => row == "0000"));
    }

    [Test("генератор: плотность вне 0..1 отклоняется")]
    public static void RejectsInvalidDensity()
    {
        Check.Throws<ArgumentOutOfRangeException>(() => MatrixGenerator.GenerateRandom(2, 2, 1.5, 1));
    }
}
