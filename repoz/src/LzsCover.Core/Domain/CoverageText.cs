using LzsCover.Core.Domain;

namespace LzsCover.Core.Domain;

/// <summary>Single source of user-facing labels for statuses, methods and tie-break rules.</summary>
public static class CoverageText
{
    public static string StatusLabel(CoverageStatus status) => status switch
    {
        CoverageStatus.ProvenOptimal => "покрытие найдено",
        CoverageStatus.Feasible => "допустимое решение",
        CoverageStatus.NoCoverage => "покрытия нет",
        CoverageStatus.Cancelled => "отменено пользователем",
        CoverageStatus.LimitReached => "лимит поиска",
        _ => status.ToString(),
    };

    public static string MethodLabel(SolverKind kind) => kind switch
    {
        SolverKind.Greedy => "Вариант 1",
        SolverKind.Exact => "Поиск покрытия",
        SolverKind.BruteForce => "полный перебор (эталон)",
        _ => kind.ToString(),
    };

    public static string TieBreakLabel(EqualityTieBreak tieBreak) => tieBreak switch
    {
        EqualityTieBreak.FirstIndex => "первый по индексу",
        EqualityTieBreak.LastIndex => "последний по индексу",
        _ => tieBreak.ToString(),
    };
}
