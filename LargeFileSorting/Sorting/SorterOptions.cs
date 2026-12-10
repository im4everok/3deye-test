using System.Globalization;
using LargeFileSorting.CommandLine;

namespace LargeFileSorting.Sorting;

/// <param name="InputPath"></param>
/// <param name="OutputPath"></param>
/// <param name="MemoryBytes">budget for recrods held in memory. split among workers.
///  peak can be more - GC took 2.5 times more in benchmark. we can put a hard cap 
///  via DOTNET_GCHeapHardLimit, but that made app run 50% slower in benchmark</param>
/// <param name="WorkerCount">how many threads will write and sort batches. only 1 reads at a time</param>
/// <param name="TemporaryDirectory">where we write sorted files</param>
/// <param name="MaxFilesPerMerge">lower - more disk/io ( more reads/writes), higher - 
/// - more open files,</param>
public sealed record SorterOptions(
    string InputPath,
    string OutputPath,
    long MemoryBytes,
    int WorkerCount,
    string TemporaryDirectory,
    int MaxFilesPerMerge)
{
    public const long DefaultMemoryBytes = 256L * 1024 * 1024;
    public const int DefaultMaxFilesPerMerge = 128;
    public const int MinimumFilesPerMerge = 2;

    // size 1 GB, single run, 16 logical cores
    //Workers	Memory	Time
    // 1	    256 MB	45.0 s
    // 2	    256 MB	29.7 s
    // 4	    256 MB	23.6 s
    // 8	    256 MB	28.2 s
    // 16	    256 MB	30.8 s
    // 8	    1 GB	22.4 s
    // 16	    1 GB	24.4 s
    private const int MaximumDefaultWorkerCount = 4;

    private const string Usage =
        "Usage: Sorter --input <path> --output <path> [--memory <bytes>] [--workers <count>] " +
        "[--temp-directory <path>] [--max-files-per-merge <count>]";

    public static int DefaultWorkerCount => Math.Min(Environment.ProcessorCount, MaximumDefaultWorkerCount);

    public static SorterOptions Parse(string[] arguments)
    {
        CommandLineOptions options = CommandLineOptions.Parse(
            arguments,
            Usage,
            "--input",
            "--output",
            "--memory",
            "--workers",
            "--temp-directory",
            "--max-files-per-merge");

        string inputPath = Path.GetFullPath(options.GetRequired("--input"));
        string outputPath = Path.GetFullPath(options.GetRequired("--output"));

        long memoryBytes = DefaultMemoryBytes;
        if (options.GetOptional("--memory") is string memory &&
            (!long.TryParse(memory, NumberStyles.None, CultureInfo.InvariantCulture, out memoryBytes) || memoryBytes <= 0))
        {
            throw new ArgumentException("Memory must be a positive integer byte count.");
        }

        int workerCount = DefaultWorkerCount;
        if (options.GetOptional("--workers") is string workers &&
            (!int.TryParse(workers, NumberStyles.None, CultureInfo.InvariantCulture, out workerCount) || workerCount <= 0))
        {
            throw new ArgumentException("Workers must be a positive integer.");
        }

        int maxFilesPerMerge = DefaultMaxFilesPerMerge;
        if (options.GetOptional("--max-files-per-merge") is string maxFiles &&
            (!int.TryParse(maxFiles, NumberStyles.None, CultureInfo.InvariantCulture, out maxFilesPerMerge) ||
            maxFilesPerMerge < MinimumFilesPerMerge))
        {
            throw new ArgumentException($"Maximum files per merge must be an integer of at least {MinimumFilesPerMerge}.");
        }

        string? temporaryDirectory = options.GetOptional("--temp-directory");
        if (temporaryDirectory is not null && string.IsNullOrWhiteSpace(temporaryDirectory))
        {
            throw new ArgumentException("Temporary directory must not be empty.");
        }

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

        if (!Directory.Exists(temporaryParent))
        {
            throw new DirectoryNotFoundException("Temporary directory does not exist.");
        }

        return new SorterOptions(inputPath, outputPath, memoryBytes, workerCount, temporaryParent, maxFilesPerMerge);
    }
}
