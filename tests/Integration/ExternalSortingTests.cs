using System.Text;

namespace LargeFileSorting.IntegrationTests;

public sealed class ExternalSortingTests
{
    [Theory]
    [InlineData("shuffled")]
    [InlineData("sorted")]
    [InlineData("reverse")]
    public async Task Sort_WithMultipleRecordBatches_PreservesOrderAndRecords(string arrangement)
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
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
        string[] shuffled =
        [
            "5.Banana",
            "0.A",
            "7.🍎",
            "2.Apple",
            "6.Ç",
            "1.A",
            "4.Banana",
            "3.Apple"
        ];
        string[] input = arrangement switch
        {
            "sorted" => ordered,
            "reverse" => ordered.Reverse().ToArray(),
            _ => shuffled
        };
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input) + '\n');
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "300",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal(ordered, OutputAssertions.ReadRecords(outputPath));
        OutputAssertions.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
    }

    [Fact]
    public async Task Sort_WithOneAndFourWorkers_PreservesOrderAndRecords()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string singleWorkerOutputPath = workspace.FilePath("single-worker-output.txt");
        string fourWorkerOutputPath = workspace.FilePath("four-worker-output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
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

        ConsoleResult singleWorker = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", singleWorkerOutputPath,
            "--memory", "300",
            "--workers", "1",
            "--temp-directory", temporaryParent);
        ConsoleResult fourWorkers = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", fourWorkerOutputPath,
            "--memory", "1200",
            "--workers", "4",
            "--temp-directory", temporaryParent);

        Assert.True(singleWorker.ExitCode == 0, singleWorker.StandardError);
        Assert.True(fourWorkers.ExitCode == 0, fourWorkers.StandardError);
        OutputAssertions.AssertOrderingAndMultiset(input, singleWorkerOutputPath);
        OutputAssertions.AssertOrderingAndMultiset(input, fourWorkerOutputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, "*.tmp"));
    }

    [Fact]
    public async Task Sort_WithTwoFilesPerMerge_PreservesUnevenGroups()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] group =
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
        string[] input = [.. Enumerable.Range(0, 5).SelectMany(_ => group)];
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input));
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "300",
            "--workers", "1",
            "--temp-directory", temporaryParent,
            "--max-files-per-merge", "2");

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        OutputAssertions.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, "*.tmp"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task Sort_WithManyRandomRecordsAndSeveralMergePasses_MatchesInMemorySort(int workers)
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] texts = ["Apple", "apple", "Banana is yellow", "Äpfel", "🍎", "A", "A ", "Cherry isthebest", "z.z"];
        Random random = new(2026);
        string[] input = [.. Enumerable.Range(0, 5_000).Select(_ =>
            $"{random.NextInt64(0, 1_000)}. {texts[random.Next(texts.Length)]}")];
        File.WriteAllText(inputPath, string.Join('\n', input) + '\n', new UTF8Encoding(false));
        string[] expected = [.. input
            .Select(record => (Record: record, Separator: record.IndexOf(". ", StringComparison.Ordinal)))
            .OrderBy(entry => entry.Record[(entry.Separator + 2)..], StringComparer.Ordinal)
            .ThenBy(entry => long.Parse(entry.Record[..entry.Separator]))
            .Select(entry => entry.Record)];

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", (workers * 2_000).ToString(),
            "--workers", workers.ToString(),
            "--temp-directory", temporaryParent,
            "--max-files-per-merge", "3");

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(expected, OutputAssertions.ReadRecords(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
    }

    [Fact]
    public async Task Sort_WithLineLargerThanBatch_ReportsLineAndCleansPartialWork()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes($"1. short\n2. short\n3. {new string('x', 100)}\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "200",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 3", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("memory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, "*.tmp"));
    }

    [Fact]
    public async Task Sort_WithMemoryTooSmallForWorkers_FailsWithoutLeavingFiles()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        File.WriteAllText(inputPath, "1. record\n");

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "100",
            "--workers", "4",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("too small", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, "*.tmp"));
    }

    [Theory]
    [InlineData(1, "300")]
    [InlineData(4, "1200")]
    public async Task Sort_WithLateMalformedRecord_CleansPartialWork(int workers, string memoryBytes)
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes(
            "9.ninth\n8.eighth\n7.seventh\n6.sixth\n5.fifth\n4.fourth\n3.third\n2.second\n" +
            "1.first\n0.zeroth\n10.tenth\n11.eleventh\n\n12.twelfth\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", memoryBytes,
            "--workers", workers.ToString(),
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 13", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("blank", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, "*.tmp"));
    }
}
