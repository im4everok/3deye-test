using System.Globalization;
using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;
using Record = LargeFileSorting.Application.Records.Record;

namespace Sorter.Tests;

public sealed class GeneratorToSorterWorkflowTests
{
    [Fact]
    public async Task Seeded_workflow_forces_repeated_merge_passes_with_one_and_four_workers()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "generated.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        const int sizeBytes = 2048;
        const int seed = 2026;

        ConsoleResult generated = await GeneratorConsole.RunAsync(
            "--output", inputPath,
            "--size", sizeBytes.ToString(CultureInfo.InvariantCulture),
            "--seed", seed.ToString(CultureInfo.InvariantCulture));

        Assert.True(generated.ExitCode == 0, generated.StandardError);
        Assert.Equal(string.Empty, generated.StandardError);
        Assert.Contains($"Seed: {seed}", generated.StandardOutput, StringComparison.Ordinal);
        byte[] inputBytes = File.ReadAllBytes(inputPath);
        Assert.NotEmpty(inputBytes);
        Assert.True(inputBytes.Length <= sizeBytes);
        Assert.DoesNotContain((byte)'\r', inputBytes);
        string[] inputRecords = SortedOutput.ReadRecords(inputPath);
        Assert.True(inputRecords.Length >= 36, $"Expected at least 36 Records but found {inputRecords.Length}.");
        Assert.Equal(0, inputRecords.Length % 2);
        bool hasIndependentNumbers = false;
        for (int index = 0; index < inputRecords.Length; index += 2)
        {
            Record first = RecordParser.Parse(inputRecords[index]);
            Record second = RecordParser.Parse(inputRecords[index + 1]);
            Assert.Equal(first.Text, second.Text);
            hasIndependentNumbers |= first.Number != second.Number;
        }

        Assert.True(hasIndependentNumbers, "Every generated duplicate-text pair had identical numbers.");
        foreach (int workers in new[] { 1, 4 })
        {
            string outputPath = Path.Combine(directory.Path, $"sorted-{workers}.txt");
            string memoryBytes = (5000 + (workers + 1L) * FileBuffer.SizeBytes).ToString(CultureInfo.InvariantCulture);
            ConsoleResult sorted = await SorterConsole.RunAsync(
                "--input", inputPath,
                "--output", outputPath,
                "--memory", memoryBytes,
                "--workers", workers.ToString(CultureInfo.InvariantCulture),
                "--temp-directory", temporaryParent,
                "--max-files-per-merge", "2");

            Assert.True(sorted.ExitCode == 0, sorted.StandardError);
            Assert.Equal(string.Empty, sorted.StandardError);
            SortedOutput.AssertOrderingAndMultiset(inputRecords, outputPath);
            byte[] outputBytes = File.ReadAllBytes(outputPath);
            Assert.NotEmpty(outputBytes);
            Assert.Equal((byte)'\n', outputBytes[^1]);
            Assert.DoesNotContain((byte)'\r', outputBytes);
            Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
            Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
            Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
        }

        Assert.Empty(Directory.GetFiles(directory.Path, ".generator-*.tmp"));
    }
}
