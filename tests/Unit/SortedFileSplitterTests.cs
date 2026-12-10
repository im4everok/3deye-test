using System.Text;
using LargeFileSorting.Sorting;
using Record = LargeFileSorting.Records.Record;

namespace LargeFileSorting.UnitTests;

public sealed class SortedFileSplitterTests
{
    private const long ThreeRecordsOfSixCharacters = 3 * (80 + 2 * 6);

    [Theory]
    [InlineData(1, 10, 4)]
    [InlineData(4, 40, 14)]
    public void CreateSortedFiles_CutsBatchesAtCapacityAndSortsEachFile(int workers, int recordCount, int expectedFiles)
    {
        using TemporaryDirectory directory = new();
        string[] input = [.. Enumerable.Range(0, recordCount).Select(index => $"{index % 10}. {(char)('z' - index % 26)}{(char)('a' + index % 7)}x")];
        string inputPath = directory.FilePath("input.txt");
        File.WriteAllText(inputPath, string.Join('\n', input) + '\n', new UTF8Encoding(false));
        SortedFileSplitter splitter = new(directory.Path, workers, workers * ThreeRecordsOfSixCharacters);

        IReadOnlyList<string> files = splitter.CreateSortedFiles(inputPath);

        Assert.Equal(expectedFiles, files.Count);
        List<string> allRecords = [];
        foreach (string file in files)
        {
            List<Record> records = ReadAll(file);
            Assert.InRange(records.Count, 1, 3);
            Assert.Equal(records.Order(), records);
            allRecords.AddRange(records.Select(record => record.Content));
        }

        Assert.Equal(input.Order(StringComparer.Ordinal), allRecords.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Constructor_WhenMemoryCannotHoldAnyLine_Throws()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new SortedFileSplitter(Path.GetTempPath(), workerCount: 4, memoryBytes: 320));

        Assert.Contains("too small", exception.Message);
    }

    [Fact]
    public void CreateSortedFiles_WithMalformedLineAndSeveralWorkers_ThrowsTheReaderError()
    {
        using TemporaryDirectory directory = new();
        string inputPath = directory.FilePath("input.txt");
        string validLines = string.Concat(Enumerable.Range(0, 20).Select(index => $"{index}. abc\n"));
        File.WriteAllText(inputPath, validLines + "broken\n");
        SortedFileSplitter splitter = new(directory.Path, workerCount: 4, memoryBytes: 4 * ThreeRecordsOfSixCharacters);

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => splitter.CreateSortedFiles(inputPath));

        Assert.Contains("Line 21", exception.Message);
    }

    private static List<Record> ReadAll(string path)
    {
        List<Record> records = [];
        using SortedFileReader reader = new(path);
        while (reader.Read() is Record record)
        {
            records.Add(record);
        }

        return records;
    }
}
