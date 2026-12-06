using System.Globalization;
using System.Text;

namespace Generator;

internal static class GeneratorApplication
{
    private static readonly UTF8Encoding Utf8 = new(false);
    private static readonly string[] Words =
    [
        "apple", "banana", "cherry", "apricot", "plum", "melon", "orange", "peach",
        "river", "stone", "cloud", "forest", "meadow", "island", "harbor", "garden",
        "café", "naïve", "東京", "🍎", "Äpfel", "åpple", "привіт", "ελληνικά"
    ];

    public static int Run(string[] args)
    {
        try
        {
            (string outputPath, long size, int seed) = ParseArguments(args);
            Generate(outputPath, size, new Random(seed));
            Console.WriteLine($"Seed: {seed}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Error: {exception.Message}");
            return 1;
        }
    }

    private static (string OutputPath, long Size, int Seed) ParseArguments(string[] args)
    {
        if (args.Length == 0 || args.Length % 2 != 0)
        {
            throw new ArgumentException("Usage: Generator --output <path> --size <bytes> [--seed <integer>]");
        }

        Dictionary<string, string> options = new(StringComparer.Ordinal);
        for (int index = 0; index < args.Length; index += 2)
        {
            string option = args[index];
            if (option is not "--output" and not "--size" and not "--seed")
            {
                throw new ArgumentException(
                    $"Unknown option '{option}'. Usage: Generator --output <path> --size <bytes> [--seed <integer>]");
            }

            if (!options.TryAdd(option, args[index + 1]))
            {
                throw new ArgumentException($"Option '{option}' was provided more than once.");
            }
        }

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

        string outputPath = Path.GetFullPath(output);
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

        return (outputPath, size, seed);
    }

    private static void Generate(string outputPath, long size, Random random)
    {
        string[] phrases = CreatePhrasePool(random);
        string outputDirectory = Path.GetDirectoryName(outputPath) ?? string.Empty;
        string stagingPath = Path.Combine(outputDirectory, $".generator-{Guid.NewGuid():N}.tmp");
        long bytesWritten = 0;
        try
        {
            using (FileStream stream = new(
                stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.SequentialScan))
            using (StreamWriter writer = new(stream, Utf8) { NewLine = "\n" })
            {
                while (true)
                {
                    string text = phrases[random.Next(phrases.Length)];
                    string first = CreateRecord(random.NextInt64(long.MaxValue), text);
                    string second = CreateRecord(random.NextInt64(long.MaxValue), text);
                    long pairBytes = Utf8.GetByteCount(first) + 1L + Utf8.GetByteCount(second) + 1L;
                    if (pairBytes > size - bytesWritten)
                    {
                        break;
                    }

                    writer.Write(first);
                    writer.Write('\n');
                    writer.Write(second);
                    writer.Write('\n');
                    bytesWritten += pairBytes;
                }
            }

            if (bytesWritten == 0)
            {
                throw new InvalidDataException("The size is too small for one complete duplicate-text pair.");
            }

            File.Move(stagingPath, outputPath);
        }
        finally
        {
            File.Delete(stagingPath);
        }
    }

    private static string[] CreatePhrasePool(Random random)
    {
        string[] phrases = new string[32];
        for (int index = 0; index < phrases.Length; index++)
        {
            phrases[index] = $"{Words[random.Next(Words.Length)]} {Words[random.Next(Words.Length)]}";
        }

        return phrases;
    }

    private static string CreateRecord(long number, string text)
    {
        return number.ToString(CultureInfo.InvariantCulture) + ". " + text;
    }
}
