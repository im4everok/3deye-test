namespace Sorter.Tests;

internal static class SorterConsole
{
    public static Task<ConsoleResult> RunAsync(params string[] arguments)
    {
        return ConsoleRunner.RunAsync("Sorter.dll", "Sorter", arguments);
    }

    public static Task<ConsoleResult> RunAsync(
        IReadOnlyDictionary<string, string> environment,
        params string[] arguments)
    {
        return ConsoleRunner.RunAsync("Sorter.dll", "Sorter", arguments, environment);
    }
}
