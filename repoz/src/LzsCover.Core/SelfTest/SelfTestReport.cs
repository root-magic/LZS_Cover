namespace LzsCover.Core.SelfTest;

/// <summary>One executed self-check scenario.</summary>
public sealed record SelfTestResult(string Name, bool Passed, string Detail);

/// <summary>Aggregated self-check report (specification F-11).</summary>
public sealed class SelfTestReport
{
    public SelfTestReport(IReadOnlyList<SelfTestResult> results, long elapsedMilliseconds)
    {
        Results = results;
        ElapsedMilliseconds = elapsedMilliseconds;
    }

    public IReadOnlyList<SelfTestResult> Results { get; }

    public long ElapsedMilliseconds { get; }

    public int Passed => Results.Count(r => r.Passed);

    public int Failed => Results.Count(r => !r.Passed);

    public bool AllPassed => Failed == 0;

    public string Summary => AllPassed
        ? $"Все проверки пройдены: {Passed}."
        : $"Провалено {Failed} из {Results.Count}.";
}
