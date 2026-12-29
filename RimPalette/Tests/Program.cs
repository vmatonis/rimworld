namespace RimPalette.Tests;

internal static partial class Program
{
    static int passed, failed;

    static int Main(string[] args)
    {
        string? package = null, managed = null;
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || args[i] is not ("--package" or "--managed"))
            {
                Console.Error.WriteLine("Usage: dotnet run --project Tests -c Release -- [--package ZIP] [--managed DIR]");
                return 2;
            }
            if (args[i] == "--package") package = args[i + 1];
            else managed = args[i + 1];
        }

        SearchTests();
        RankingTests();
        ArchitectTests();
        RegistryTests();
        ReleaseTests(package, managed);
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static void Test(string name, Action check)
    {
        try
        {
            check();
            passed++;
        }
        catch (Exception ex)
        {
            failed++;
            Console.Error.WriteLine($"FAIL {name}\n{ex}");
        }
    }

    static void Check(bool condition, string diagnostic)
    {
        if (!condition) throw new InvalidOperationException(diagnostic);
    }

    static void Sequence<T>(IEnumerable<T> actual, params T[] expected)
    {
        var values = actual.ToArray();
        Check(values.SequenceEqual(expected),
            $"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", values)}]");
    }
}
