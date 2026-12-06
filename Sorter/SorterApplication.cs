using System.Globalization;

namespace Sorter;

internal static class SorterApplication
{
    private const long DefaultMemoryBytes = 256L * 1024 * 1024;
    private const int DefaultMergeFanIn = 128;
    private static readonly int DefaultWorkerCount = Math.Min(Environment.ProcessorCount, 4);

    public static int Run(string[] args)
    {
        try
        {
            SorterOptions options = ParseArguments(args);
            StorageSpace.Validate(options.InputPath, options.OutputPath, options.TemporaryDirectory);
            string workingDirectory = Path.Combine(options.TemporaryDirectory, $"sorter-{Guid.NewGuid():N}");
            Directory.CreateDirectory(workingDirectory);
            try
            {
                ExternalSorter.Sort(
                    options.InputPath,
                    options.OutputPath,
                    options.MemoryBytes,
                    options.WorkerCount,
                    workingDirectory,
                    options.MergeFanIn);
            }
            finally
            {
                Directory.Delete(workingDirectory, recursive: true);
            }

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
        if (args.Length == 0 || args.Length % 2 != 0)
        {
            throw new ArgumentException(
                "Usage: Sorter --input <path> --output <path> [--memory <bytes>] [--workers <count>] " +
                "[--temp-directory <path>] [--merge-fan-in <count>]");
        }

        Dictionary<string, string> options = new(StringComparer.Ordinal);
        for (int index = 0; index < args.Length; index += 2)
        {
            string option = args[index];
            if (option is not "--input" and not "--output" and not "--memory" and not "--workers" and
                not "--temp-directory" and not "--merge-fan-in")
            {
                throw new ArgumentException(
                    $"Unknown option '{option}'. Usage: Sorter --input <path> --output <path> " +
                    "[--memory <bytes>] [--workers <count>] [--temp-directory <path>] " +
                    "[--merge-fan-in <count>]");
            }

            if (!options.TryAdd(option, args[index + 1]))
            {
                throw new ArgumentException($"Option '{option}' was provided more than once.");
            }
        }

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

        int mergeFanIn = DefaultMergeFanIn;
        if (options.TryGetValue("--merge-fan-in", out string? fanIn) &&
            (!int.TryParse(fanIn, NumberStyles.None, CultureInfo.InvariantCulture, out mergeFanIn) || mergeFanIn < 2))
        {
            throw new ArgumentException("Merge fan-in must be an integer of at least 2.");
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

        if (File.Exists(outputPath) || Directory.Exists(outputPath))
        {
            throw new IOException("Output path already exists.");
        }

        string outputDirectory = Path.GetDirectoryName(outputPath) ??
            throw new IOException("Output directory could not be determined.");
        if (!Directory.Exists(outputDirectory))
        {
            throw new DirectoryNotFoundException("Output directory does not exist.");
        }

        if (!Directory.Exists(temporaryParent))
        {
            throw new DirectoryNotFoundException("Temporary directory does not exist.");
        }

        return new SorterOptions(inputPath, outputPath, memoryBytes, workerCount, temporaryParent, mergeFanIn);
    }

    private sealed record SorterOptions(
        string InputPath,
        string OutputPath,
        long MemoryBytes,
        int WorkerCount,
        string TemporaryDirectory,
        int MergeFanIn);
}
