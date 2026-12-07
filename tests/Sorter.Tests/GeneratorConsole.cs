namespace Sorter.Tests;

internal static class GeneratorConsole
{
    public static Task<ConsoleResult> RunAsync(params string[] arguments)
    {
        return ConsoleRunner.RunAsync("Generator.dll", "Generator", arguments);
    }
}
