namespace LzsCover.Tests;

using System.Reflection;

/// <summary>Marks a static test method for <see cref="TestRunner"/>.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class TestAttribute : Attribute
{
    public TestAttribute(string? name = null) => Name = name;

    public string? Name { get; }
}

internal static class Check
{
    public static void True(bool condition, string what = "условие")
    {
        if (!condition)
        {
            throw new TestFailureException($"ожидалось истинное {what}");
        }
    }

    public static void False(bool condition, string what = "условие")
    {
        if (condition)
        {
            throw new TestFailureException($"ожидалось ложное {what}");
        }
    }

    public static void Equal<T>(T expected, T actual, string what = "значение")
        where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new TestFailureException($"{what}: ожидалось «{expected}», получено «{actual}»");
        }
    }

    public static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string what = "последовательность")
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new TestFailureException(
                $"{what}: ожидалось [{string.Join(", ", expected)}], получено [{string.Join(", ", actual)}]");
        }
    }

    public static TException Throws<TException>(Action action, string what = "исключение")
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException error)
        {
            return error;
        }
        catch (Exception other)
        {
            throw new TestFailureException($"{what}: ожидалось {typeof(TException).Name}, получено {other.GetType().Name}");
        }

        throw new TestFailureException($"{what}: исключение {typeof(TException).Name} не было брошено");
    }
}

internal sealed class TestFailureException(string message) : Exception(message);

internal static class TestRunner
{
    public static int Run(string? filter)
    {
        var methods = Assembly.GetExecutingAssembly()
            .GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(method => method.GetCustomAttribute<TestAttribute>() is not null)
            .Where(method => filter is null ||
                             $"{method.DeclaringType!.Name}.{method.Name}".Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(method => method.DeclaringType!.Name, StringComparer.Ordinal)
            .ThenBy(method => method.Name, StringComparer.Ordinal)
            .ToArray();

        int passed = 0;
        var failures = new List<(string Name, string Message)>();
        Console.WriteLine($"LzsCover tests: {methods.Length} case(s)");
        Console.WriteLine();

        foreach (MethodInfo method in methods)
        {
            string label = $"{method.DeclaringType!.Name}.{method.Name}";
            try
            {
                method.Invoke(null, null);
                passed++;
                Console.WriteLine($"  PASS  {label}");
            }
            catch (TargetInvocationException wrapper) when (wrapper.InnerException is not null)
            {
                failures.Add((label, wrapper.InnerException.Message));
                Console.WriteLine($"  FAIL  {label}");
                Console.WriteLine($"        {wrapper.InnerException.Message}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"{passed} passed, {failures.Count} failed");
        if (failures.Count == 0)
        {
            return 0;
        }

        Console.WriteLine();
        Console.WriteLine("Failures:");
        foreach ((string name, string message) in failures)
        {
            Console.WriteLine($"  - {name}: {message}");
        }

        return 1;
    }
}
