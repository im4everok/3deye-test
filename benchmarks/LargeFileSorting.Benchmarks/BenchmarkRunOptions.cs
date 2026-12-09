using System.Globalization;

namespace LargeFileSorting.Benchmarks;

internal static class BenchmarkEnvironment
{
    public const string FixtureBytesVariable = "LARGE_FILE_SORTING_BENCHMARK_FIXTURE_BYTES";
    public const string ResultsPathVariable = "LARGE_FILE_SORTING_BENCHMARK_RESULTS_PATH";
}

internal sealed record BenchmarkRunOptions(long FixtureSizeBytes, int IterationCount, string ResultsPath)
{
    private const long DefaultFixtureSizeBytes = 500L * 1024 * 1024;
    private const long SmokeFixtureSizeBytes = 1024 * 1024;

    public static string Usage =>
        "Options: [--smoke] [--fixture-size-mib <positive integer>] [BenchmarkDotNet arguments such as --filter]. " +
        "The default fixture is 500 MiB with three iterations; --smoke selects a one MiB fixture and one iteration.";

    public static BenchmarkRunOptions Parse(string[] args, out string[] benchmarkArguments)
    {
        bool smoke = false;
        long? fixtureSizeBytes = null;
        List<string> remaining = [];
        for (int index = 0; index < args.Length; index++)
        {
            if (args[index] == "--smoke")
            {
                smoke = true;
                continue;
            }

            if (args[index] == "--fixture-size-mib")
            {
                if (++index >= args.Length ||
                    !long.TryParse(args[index], NumberStyles.None, CultureInfo.InvariantCulture, out long fixtureSizeMiB) ||
                    fixtureSizeMiB <= 0 ||
                    fixtureSizeMiB > long.MaxValue / (1024 * 1024))
                {
                    throw new ArgumentException("--fixture-size-mib requires a positive integer.");
                }

                fixtureSizeBytes = checked(fixtureSizeMiB * 1024 * 1024);
                continue;
            }

            remaining.Add(args[index]);
        }

        benchmarkArguments = [.. remaining];
        long selectedSize = fixtureSizeBytes ?? (smoke ? SmokeFixtureSizeBytes : DefaultFixtureSizeBytes);
        string resultsPath = Path.GetFullPath(Path.Combine(
            Environment.CurrentDirectory,
            "BenchmarkDotNet.Artifacts",
            "results",
            $"large-file-sorting-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv"));
        return new BenchmarkRunOptions(selectedSize, smoke ? 1 : 3, resultsPath);
    }
}
