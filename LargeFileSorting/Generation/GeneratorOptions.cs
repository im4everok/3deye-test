using System.Globalization;
using LargeFileSorting.CommandLine;

namespace LargeFileSorting.Generation;

public sealed record GeneratorOptions(string OutputPath, long SizeBytes, int Seed)
{
    private const string Usage = "Usage: Generator --output <path> --size <bytes> [--seed <integer>]";

    public static GeneratorOptions Parse(string[] arguments)
    {
        CommandLineOptions options = CommandLineOptions.Parse(arguments, Usage, "--output", "--size", "--seed");
        string outputPath = options.GetRequired("--output");

        if (!long.TryParse(options.GetRequired("--size"), NumberStyles.None, CultureInfo.InvariantCulture, out long sizeBytes))
        {
            throw new ArgumentException("Size must be a non-negative integer byte count.");
        }

        int seed = Random.Shared.Next();
        if (options.GetOptional("--seed") is string seedText &&
            !int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
        {
            throw new ArgumentException("Seed must be a 32-bit integer.");
        }

        return new GeneratorOptions(outputPath, sizeBytes, seed);
    }
}
