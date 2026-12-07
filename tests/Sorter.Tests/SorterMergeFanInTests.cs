using System.Text;

namespace Sorter.Tests;

public sealed class SorterMergeFanInTests
{
    public static TheoryData<string> InvalidFanInValues => new()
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
    public async Task Small_fan_in_merges_multiple_levels_and_preserves_every_record()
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
            "2.same",
            "4.same",
            "9.same",
            "0.Å",
            "2.same",
            "4. 🍎",
            "1.Apple"
        ];
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input));
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "139264",
            "--workers", "1",
            "--temp-directory", temporaryParent,
            "--merge-fan-in", "2");

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal(
            [
                "1.Apple",
                "7.Apple",
                "2.same",
                "2.same",
                "2.same",
                "4.same",
                "9.same",
                "9.same",
                "0.Å",
                "4. 🍎",
                "4. 🍎"
            ],
            SortedOutput.ReadRecords(outputPath));
        Assert.Equal(
            Encoding.UTF8.GetBytes(string.Join('\n', SortedOutput.ReadRecords(outputPath)) + '\n'),
            File.ReadAllBytes(outputPath));
        SortedOutput.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }

    [Theory]
    [MemberData(nameof(InvalidFanInValues))]
    public async Task Invalid_fan_in_is_rejected_before_processing(string fanIn)
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes = Encoding.UTF8.GetBytes("1. record\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--merge-fan-in", fanIn);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("fan-in", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Fan_in_whose_input_buffers_exceed_memory_is_rejected_and_cleans_working_directory()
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
            "--merge-fan-in", "2");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("memory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("merge", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
    }
}
