using System.Text;

namespace Sorter;

internal static class SorterApplication
{
    public static int Run(string[] args)
    {
        try
        {
            (string inputPath, string outputPath) = ParseArguments(args);
            Chunk chunk = ReadChunk(inputPath);
            chunk.Sort();
            WriteOutput(outputPath, chunk.Records);
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Error: {exception.Message}");
            return 1;
        }
    }

    private static (string InputPath, string OutputPath) ParseArguments(string[] args)
    {
        if (args.Length == 0 || args.Length % 2 != 0)
        {
            throw new ArgumentException("Usage: Sorter --input <path> --output <path>");
        }

        Dictionary<string, string> options = new(StringComparer.Ordinal);
        for (int index = 0; index < args.Length; index += 2)
        {
            string option = args[index];
            if (option is not "--input" and not "--output")
            {
                throw new ArgumentException($"Unknown option '{option}'. Usage: Sorter --input <path> --output <path>");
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

        string inputPath = Path.GetFullPath(input);
        string outputPath = Path.GetFullPath(output);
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

        return (inputPath, outputPath);
    }

    private static Chunk ReadChunk(string inputPath)
    {
        Chunk chunk = new();
        using FileStream stream = new(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        RecordReader reader = new(stream);
        while (reader.Read() is Record record)
        {
            chunk.Add(record);
        }

        return chunk;
    }

    private static void WriteOutput(string outputPath, IEnumerable<Record> records)
    {
        string outputDirectory = Path.GetDirectoryName(outputPath)!;
        string stagingPath = Path.Combine(outputDirectory, $".sorter-{Guid.NewGuid():N}.tmp");
        bool stagingCreated = false;
        try
        {
            using (FileStream stream = new(stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stagingCreated = true;
                using StreamWriter writer = new(stream, new UTF8Encoding(false)) { NewLine = "\n" };
                foreach (Record record in records)
                {
                    writer.WriteLine(record.Content);
                }
            }

            File.Move(stagingPath, outputPath);
        }
        finally
        {
            if (stagingCreated)
            {
                File.Delete(stagingPath);
            }
        }
    }
}
