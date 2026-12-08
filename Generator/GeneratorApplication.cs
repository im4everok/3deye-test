using System.Globalization;
using ConsoleApplications;
using LargeFileSorting.Application.Generation;
using LargeFileSorting.Infrastructure.Files;
using LargeFileSorting.Infrastructure.Generation;

namespace Generator;

internal static class GeneratorApplication
{
    private const string Usage = "Usage: Generator --output <path> --size <bytes> [--seed <integer>]";

    public static int Run(string[] args)
    {
        try
        {
            GeneratorOptions options = ParseArguments(args);
            using StagedGenerationOutput output = new(options.OutputPath);
            RecordGenerator.Generate(options, output);
            Console.WriteLine($"Seed: {options.Seed}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Error: {exception.Message}");
            return 1;
        }
    }

    private static GeneratorOptions ParseArguments(string[] args)
    {
        Dictionary<string, string> options = PairedOptionParser.Parse(
            args,
            Usage,
            "--output",
            "--size",
            "--seed");

        if (!options.TryGetValue("--output", out string? output) || string.IsNullOrWhiteSpace(output) ||
            !options.TryGetValue("--size", out string? sizeText) || string.IsNullOrWhiteSpace(sizeText))
        {
            throw new ArgumentException("Both --output and --size are required.");
        }

        if (!long.TryParse(sizeText, NumberStyles.None, CultureInfo.InvariantCulture, out long size))
        {
            throw new ArgumentException("Size must be a non-negative integer byte count.");
        }

        int seed = Random.Shared.Next();
        if (options.TryGetValue("--seed", out string? seedText) &&
            !int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
        {
            throw new ArgumentException("Seed must be a 32-bit integer.");
        }

        string outputPath = NewOutputPath.Validate(output);
        return new GeneratorOptions(outputPath, size, seed);
    }
}
