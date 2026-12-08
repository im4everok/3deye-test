using System.Text;

namespace Sorter.Tests;

public sealed class SorterMaxFilesPerMergeTests
{
    public static TheoryData<string> InvalidMaxFilesPerMergeValues => new()
    {
        { string.Empty },
        { "0" },
        { "1" },
        { "-1" },
        { "2.5" },
        { "not-a-number" },
        { "2147483648" }
    };

    [Fact]
    public async Task Small_max_files_per_merge_merges_multiple_passes_and_preserves_every_record()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] baseRecords =
        [
            "9.same",
            "4. 🍎",
            "2.same",
            "7.Apple",
            "2.same",
            "4.same",
            "9.same",
            "0.Å",
            "2.same",
            "4. 🍎",
            "1.Apple"
        ];
        const int repetitions = 5;
        string[] input = [.. Enumerable.Range(0, repetitions).SelectMany(_ => baseRecords)];
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input));
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "139264",
            "--workers", "1",
            "--temp-directory", temporaryParent,
            "--max-files-per-merge", "2");

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        string[] outputRecords = SortedOutput.ReadRecords(outputPath);
        Assert.Equal(
            Encoding.UTF8.GetBytes(string.Join('\n', outputRecords) + '\n'),
            File.ReadAllBytes(outputPath));
        SortedOutput.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }

    [Theory]
    [MemberData(nameof(InvalidMaxFilesPerMergeValues))]
    public async Task Invalid_max_files_per_merge_is_rejected_before_processing(string maxFilesPerMerge)
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes = Encoding.UTF8.GetBytes("1. record\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--max-files-per-merge", maxFilesPerMerge);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("maximum files per merge", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Memory_too_small_for_processing_is_rejected_and_cleans_working_directory()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes("1. record\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "1",
            "--temp-directory", temporaryParent,
            "--max-files-per-merge", "2");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("memory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }
}
