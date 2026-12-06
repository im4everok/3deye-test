using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Sorter.Tests;

public sealed class GeneratorConsoleTests
{
    [Fact]
    public async Task Valid_arguments_generate_a_nonempty_lf_terminated_file_within_the_size_limit()
    {
        using var directory = new TemporaryDirectory();
        string outputPath = Path.Combine(directory.Path, "records.txt");

        ConsoleResult result = await GeneratorConsole.RunAsync(
            "--output", outputPath,
            "--size", "128",
            "--seed", "42");

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        byte[] bytes = File.ReadAllBytes(outputPath);
        Assert.NotEmpty(bytes);
        Assert.True(bytes.Length <= 128);
        Assert.Equal((byte)'\n', bytes[^1]);
    }

    [Fact]
    public async Task Generated_records_are_canonical_duplicate_text_pairs_with_independent_numbers()
    {
        using var directory = new TemporaryDirectory();
        string outputPath = Path.Combine(directory.Path, "records.txt");

        ConsoleResult result = await GeneratorConsole.RunAsync(
            "--output", outputPath,
            "--size", "4096",
            "--seed", "123");

        Assert.True(result.ExitCode == 0, result.StandardError);
        string[] records = SortedOutput.ReadRecords(outputPath);
        Assert.True(records.Length >= 8, $"Expected several pairs but found {records.Length / 2}.");
        Assert.Equal(0, records.Length % 2);
        bool hasNumericVariation = false;
        for (int index = 0; index < records.Length; index += 2)
        {
            (long firstNumber, string firstText) = ParseCanonicalRecord(records[index]);
            (long secondNumber, string secondText) = ParseCanonicalRecord(records[index + 1]);
            Assert.Equal(firstText, secondText);
            hasNumericVariation |= firstNumber != secondNumber;
        }

        Assert.True(hasNumericVariation, "Every duplicate-text pair had identical numbers.");
    }

    [Fact]
    public async Task Reported_automatic_seed_reproduces_the_generated_file()
    {
        using var directory = new TemporaryDirectory();
        string automaticPath = Path.Combine(directory.Path, "automatic.txt");
        string reproducedPath = Path.Combine(directory.Path, "reproduced.txt");

        ConsoleResult automatic = await GeneratorConsole.RunAsync(
            "--output", automaticPath,
            "--size", "2048");

        Assert.True(automatic.ExitCode == 0, automatic.StandardError);
        Match seedMatch = Regex.Match(automatic.StandardOutput, @"Seed:\s*(-?\d+)");
        Assert.True(seedMatch.Success, $"No reproducible seed was reported: {automatic.StandardOutput}");

        ConsoleResult reproduced = await GeneratorConsole.RunAsync(
            "--output", reproducedPath,
            "--size", "2048",
            "--seed", seedMatch.Groups[1].Value);

        Assert.True(reproduced.ExitCode == 0, reproduced.StandardError);
        byte[] automaticBytes = File.ReadAllBytes(automaticPath);
        Assert.NotEmpty(automaticBytes);
        Assert.Equal(automaticBytes, File.ReadAllBytes(reproducedPath));
    }

    [Fact]
    public async Task Utf8_byte_accounting_and_pair_boundaries_are_exact()
    {
        using var directory = new TemporaryDirectory();
        string referencePath = Path.Combine(directory.Path, "reference.txt");
        const int referenceSize = 4096;
        const int seed = 987;

        ConsoleResult reference = await GeneratorConsole.RunAsync(
            "--output", referencePath,
            "--size", referenceSize.ToString(CultureInfo.InvariantCulture),
            "--seed", seed.ToString(CultureInfo.InvariantCulture));

        Assert.True(reference.ExitCode == 0, reference.StandardError);
        byte[] referenceBytes = File.ReadAllBytes(referencePath);
        string[] referenceRecords = SortedOutput.ReadRecords(referencePath);
        Assert.Contains(referenceRecords, record => record.Any(character => character > 0x7F));
        long accountedBytes = referenceRecords.Sum(record => (long)Encoding.UTF8.GetByteCount(record) + 1L);
        Assert.Equal(referenceBytes.LongLength, accountedBytes);
        Assert.True(referenceBytes.LongLength <= referenceSize);
        Assert.True(referenceRecords.Length >= 4);

        string exactPath = Path.Combine(directory.Path, "exact.txt");
        ConsoleResult exact = await GeneratorConsole.RunAsync(
            "--output", exactPath,
            "--size", referenceBytes.Length.ToString(CultureInfo.InvariantCulture),
            "--seed", seed.ToString(CultureInfo.InvariantCulture));

        Assert.True(exact.ExitCode == 0, exact.StandardError);
        Assert.Equal(referenceBytes, File.ReadAllBytes(exactPath));

        string reducedPath = Path.Combine(directory.Path, "reduced.txt");
        ConsoleResult reduced = await GeneratorConsole.RunAsync(
            "--output", reducedPath,
            "--size", (referenceBytes.Length - 1).ToString(CultureInfo.InvariantCulture),
            "--seed", seed.ToString(CultureInfo.InvariantCulture));

        Assert.True(reduced.ExitCode == 0, reduced.StandardError);
        byte[] reducedBytes = File.ReadAllBytes(reducedPath);
        Assert.Equal(referenceRecords[..^2], SortedOutput.ReadRecords(reducedPath));
        int finalPairBytes = Encoding.UTF8.GetByteCount(referenceRecords[^2]) + 1 +
            Encoding.UTF8.GetByteCount(referenceRecords[^1]) + 1;
        Assert.Equal(referenceBytes.Length - finalPairBytes, reducedBytes.Length);
    }

    [Fact]
    public async Task Generated_output_is_consumed_and_sorted_by_the_sorter()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "generated.txt");
        string outputPath = Path.Combine(directory.Path, "sorted.txt");

        ConsoleResult generated = await GeneratorConsole.RunAsync(
            "--output", inputPath,
            "--size", "2048",
            "--seed", "314");

        Assert.True(generated.ExitCode == 0, generated.StandardError);
        byte[] inputBytes = File.ReadAllBytes(inputPath);
        string[] inputRecords = SortedOutput.ReadRecords(inputPath);

        ConsoleResult sorted = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.True(sorted.ExitCode == 0, sorted.StandardError);
        Assert.Equal(string.Empty, sorted.StandardError);
        SortedOutput.AssertOrderingAndMultiset(inputRecords, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
    }

    [Fact]
    public async Task Tiny_target_fails_without_publishing_output_or_temporary_files()
    {
        using var directory = new TemporaryDirectory();
        string outputPath = Path.Combine(directory.Path, "records.txt");

        ConsoleResult result = await GeneratorConsole.RunAsync(
            "--output", outputPath,
            "--size", "1",
            "--seed", "42");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("pair", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.StandardOutput);
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory.Path));
    }

    private static (long Number, string Text) ParseCanonicalRecord(string record)
    {
        int delimiter = record.IndexOf(". ", StringComparison.Ordinal);
        Assert.True(delimiter > 0, $"Record is not in canonical form: {record}");
        string numberPart = record[..delimiter];
        long number = long.Parse(numberPart, NumberStyles.None, CultureInfo.InvariantCulture);
        Assert.Equal(number.ToString(CultureInfo.InvariantCulture), numberPart);
        string text = record[(delimiter + 2)..];
        Assert.NotEmpty(text);
        Assert.DoesNotContain('\r', record);
        return (number, text);
    }
}
