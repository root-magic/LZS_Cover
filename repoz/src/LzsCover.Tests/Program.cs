namespace LzsCover.Tests;

/// <summary>
/// Entry point of the dependency-free test runner. The solution targets a
/// machine without NuGet access, so the assertions run in a plain console
/// process instead of xUnit; the test bodies use the same arrange/act/assert
/// shape and map one-to-one to xUnit facts if the package becomes available.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        string? filter = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--filter" && i + 1 < args.Length)
            {
                filter = args[i + 1];
            }
        }

        return TestRunner.Run(filter);
    }
}
