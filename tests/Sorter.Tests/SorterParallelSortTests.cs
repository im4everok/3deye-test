using System.Globalization;
using System.Text;
using LargeFileSorting.Application.Sorting;

namespace Sorter.Tests;

public sealed class SorterParallelSortTests
{
    [Fact]
    public async Task One_and_multiple_workers_preserve_ordering_and_the_exact_record_multiset()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string singleWorkerOutputPath = Path.Combine(directory.Path, "single-worker-output.txt");
        string multipleWorkerOutputPath = Path.Combine(directory.Path, "multiple-worker-output.txt");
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
            "2. same",
            "0.Å",
            "5.A ",
            "3.A",
            "4. 🍎",
            "8.same",
            "6.Apple",
            "2.same",
            "0.same",
            "5.A",
            "1.A",
            "7. 🍎",
            "3.same",
            "8.Apple",
            "4.Å",
            "6. same",
            "10.Apple"
        ];
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input));
        File.WriteAllBytes(inputPath, inputBytes);

        foreach ((int workers, string outputPath) in new[]
        {
            (1, singleWorkerOutputPath),
            (4, multipleWorkerOutputPath)
        })
        {
            string memoryBytes = (8192 + (workers + 1L) * FileBuffer.SizeBytes).ToString(CultureInfo.InvariantCulture);
            ConsoleResult result = await SorterConsole.RunAsync(
                "--input", inputPath,
                "--output", outputPath,
                "--memory", memoryBytes,
                "--workers", workers.ToString(CultureInfo.InvariantCulture),
                "--temp-directory", temporaryParent);

            Assert.True(result.ExitCode == 0, result.StandardError);
            Assert.Equal(string.Empty, result.StandardError);
            SortedOutput.AssertOrderingAndMultiset(input, outputPath);
            Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
            Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        }
    }

    [Fact]
    public async Task Parse_failure_cancels_workers_and_cleans_all_partial_work()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes(
            "9.ninth\n8.eighth\n7.seventh\n6.sixth\n5.fifth\n4.fourth\n3.third\n2.second\n" +
            "1.first\n0.zeroth\n10.tenth\n11.eleventh\n\n12.twelfth\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "335872",
            "--workers", "4",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 13", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("blank", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
    }
}
