namespace LzsCover.Tests;

using LzsCover.Core.Domain;
using LzsCover.Core.Validation;

internal static class CoverageValidatorTests
{
    private static readonly CoverageMatrix Matrix = CoverageMatrix.FromBools(new[,]
    {
        { true, true, false },
        { false, false, true },
    });

    [Test("валидатор: полное покрытие проходит")]
    public static void AcceptsCompleteCover()
    {
        var result = CoverageValidator.Validate(Matrix, new[] { 0, 1 });
        Check.True(result.IsValid);
        Check.Equal(0, result.UncoveredColumns.Count);
    }

    [Test("валидатор: непокрытый столбец обнаруживается")]
    public static void DetectsUncoveredColumn()
    {
        var result = CoverageValidator.Validate(Matrix, new[] { 0 });
        Check.False(result.IsValid);
        Check.SequenceEqual(new[] { 2 }, result.UncoveredColumns);
    }

    [Test("валидатор: повтор строки считается ошибкой")]
    public static void DetectsDuplicateRow()
    {
        var result = CoverageValidator.Validate(Matrix, new[] { 0, 0, 1 });
        Check.False(result.IsValid);
        Check.SequenceEqual(new[] { 0 }, result.DuplicateRows);
    }

    [Test("валидатор: индекс вне диапазона обнаруживается")]
    public static void DetectsOutOfRangeRow()
    {
        var result = CoverageValidator.Validate(Matrix, new[] { 5 });
        Check.False(result.IsValid);
        Check.SequenceEqual(new[] { 5 }, result.InvalidRows);
    }

    [Test("валидатор: пустой набор не покрывает обязательные столбцы")]
    public static void EmptySelectionIsInvalid()
    {
        var result = CoverageValidator.Validate(Matrix, Array.Empty<int>());
        Check.False(result.IsValid);
        Check.Equal(3, result.UncoveredColumns.Count);
    }
}
