using System.Globalization;
using ConsoleApplications;
using LargeFileSorting.Application.Sorting;
using LargeFileSorting.Infrastructure.Files;
using LargeFileSorting.Infrastructure.Sorting;

namespace Sorter;

internal static class SorterApplication
{
    private const string Usage =
        "Usage: Sorter --input <path> --output <path> [--memory <bytes>] [--workers <count>] " +
        "[--temp-directory <path>] [--max-files-per-merge <count>]";
    private const long DefaultMemoryBytes = 256L * 1024 * 1024;
    private const int DefaultMaxFilesPerMerge = 128;
    private const int MaximumDefaultWorkerCount = 4;
    private static readonly int DefaultWorkerCount = Math.Min(Environment.ProcessorCount, MaximumDefaultWorkerCount);

    public static int Run(string[] args)
    {
        try
        {
            SorterOptions options = ParseArguments(args);
            StorageSpace.Validate(options.InputPath, options.OutputPath, options.TemporaryDirectory);
            using SortingWorkingDirectory workingDirectory = new(options.TemporaryDirectory);
            SortingFiles files = new();
            ExternalSorter.Sort(options, workingDirectory.Path, files);
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Error: {exception.Message}");
            return 1;
        }
    }

    private static SorterOptions ParseArguments(string[] args)
    {
        Dictionary<string, string> options = PairedOptionParser.Parse(
            args,
            Usage,
            "--input",
            "--output",
            "--memory",
            "--workers",
            "--temp-directory",
            "--max-files-per-merge");

        if (!options.TryGetValue("--input", out string? input) || string.IsNullOrWhiteSpace(input) ||
            !options.TryGetValue("--output", out string? output) || string.IsNullOrWhiteSpace(output))
        {
            throw new ArgumentException("Both --input and --output are required.");
        }

        long memoryBytes = DefaultMemoryBytes;
        if (options.TryGetValue("--memory", out string? memory) &&
            (!long.TryParse(memory, NumberStyles.None, CultureInfo.InvariantCulture, out memoryBytes) || memoryBytes <= 0))
        {
            throw new ArgumentException("Memory must be a positive integer byte count.");
        }

        int workerCount = DefaultWorkerCount;
        if (options.TryGetValue("--workers", out string? workers) &&
            (!int.TryParse(workers, NumberStyles.None, CultureInfo.InvariantCulture, out workerCount) || workerCount <= 0))
        {
            throw new ArgumentException("Workers must be a positive integer.");
        }

        int maxFilesPerMerge = DefaultMaxFilesPerMerge;
        if (options.TryGetValue("--max-files-per-merge", out string? maxFilesPerMergeValue) &&
            (!int.TryParse(maxFilesPerMergeValue, NumberStyles.None, CultureInfo.InvariantCulture, out maxFilesPerMerge) ||
            maxFilesPerMerge < MergeResourcePlan.MinimumFilesPerMerge))
        {
            throw new ArgumentException("Maximum files per merge must be an integer of at least 2.");
        }

        if (options.TryGetValue("--temp-directory", out string? temporaryDirectory) &&
            string.IsNullOrWhiteSpace(temporaryDirectory))
        {
            throw new ArgumentException("Temporary directory must not be empty.");
        }

        string inputPath = Path.GetFullPath(input);
        string outputPath = Path.GetFullPath(output);
        string temporaryParent = Path.GetFullPath(temporaryDirectory ?? Path.GetTempPath());
        StringComparer pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        if (pathComparer.Equals(inputPath, outputPath))
        {
            throw new ArgumentException("Input and output paths must be different.");
        }

        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("Input file does not exist.", inputPath);
        }

        outputPath = NewOutputPath.Validate(outputPath);
        if (!Directory.Exists(temporaryParent))
        {
            throw new DirectoryNotFoundException("Temporary directory does not exist.");
        }

        return new SorterOptions(inputPath, outputPath, memoryBytes, workerCount, temporaryParent, maxFilesPerMerge);
    }
}
