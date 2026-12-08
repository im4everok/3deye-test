using System.Text;

namespace Sorter.Tests;

public sealed class SorterExternalSortTests
{
    [Fact]
    public async Task Multiple_record_batches_merge_in_order_and_preserve_every_record()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] input =
        [
            "9.same",
            "4. 🍎",
            "2.same",
            "7.Apple",
            "1.Apple",
            "4.same",
            "9. 🍎",
            "2.same",
            "0.Å",
            "5.A ",
            "3.A",
            "4. 🍎"
        ];
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input));
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "133120",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal(
            [
                "3.A",
                "5.A ",
                "1.Apple",
                "7.Apple",
                "2.same",
                "2.same",
                "4.same",
                "9.same",
                "0.Å",
                "4. 🍎",
                "4. 🍎",
                "9. 🍎"
            ],
            SortedOutput.ReadRecords(outputPath));
        SortedOutput.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Already_sorted_and_reverse_sorted_inputs_merge_across_sorted_file_boundaries(bool reverse)
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] ordered =
        [
            "0.A",
            "1.A",
            "2.Apple",
            "3.Apple",
            "4.Banana",
            "5.Banana",
            "6.Ç",
            "7.🍎"
        ];
        string[] input = reverse ? ordered.Reverse().ToArray() : ordered;
        File.WriteAllText(inputPath, string.Join('\n', input) + '\n', new UTF8Encoding(false));

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "133120",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(ordered, SortedOutput.ReadRecords(outputPath));
        SortedOutput.AssertOrderingAndMultiset(input, outputPath);
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }

    [Fact]
    public async Task Memory_that_cannot_cover_input_and_worker_io_buffers_fails_clearly()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes("1.A\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "65536",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("memory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("buffer", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }

    [Fact]
    public async Task Record_larger_than_the_record_batch_allowance_fails_clearly_without_partial_output()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes($"1.first\n2.{new string('x', 100)}\n3.third\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "133120",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 2", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("memory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("record", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }

    [Fact]
    public async Task Malformed_record_after_sorted_files_preserves_input_and_cleans_all_partial_work()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes(
            "5. fifth\n4. fourth\n3. third\n2. second\n1. first\n6. sixth\n\n7. seventh\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "133120",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 7", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("blank", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
    }
}
