using System.Globalization;

namespace LargeFileSorting.Benchmarks;

internal sealed record BenchmarkRunOptions(long FixtureSizeBytes, int IterationCount)
{
    public const string FixtureBytesVariable = "LARGE_FILE_SORTING_BENCHMARK_FIXTURE_BYTES";
    private const long DefaultFixtureSizeBytes = 500L * 1024 * 1024;
    private const long SmokeFixtureSizeBytes = 1024 * 1024;
    private const long BytesPerMiB = 1024 * 1024;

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
                    fixtureSizeMiB > long.MaxValue / BytesPerMiB)
                {
                    throw new ArgumentException("--fixture-size-mib requires a positive integer.");
                }

                fixtureSizeBytes = fixtureSizeMiB * BytesPerMiB;
                continue;
            }

            remaining.Add(args[index]);
        }

        benchmarkArguments = [.. remaining];
        long selectedSize = fixtureSizeBytes ?? (smoke ? SmokeFixtureSizeBytes : DefaultFixtureSizeBytes);
        return new BenchmarkRunOptions(selectedSize, smoke ? 1 : 3);
    }
}
