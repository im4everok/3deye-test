using LargeFileSorting.Files;
using LargeFileSorting.Sorting;
using Record = LargeFileSorting.Records.Record;

namespace LargeFileSorting.UnitTests;

public sealed class SortedFileMergerTests
{
    [Fact]
    public void Merge_WithMoreFilesThanAllowed_MergesInPassesAndConsumesEveryFile()
    {
        using TemporaryDirectory directory = new();
        string[][] files =
        [
            ["1. Apple", "4. Cherry"],
            ["2. Apple", "1. Banana"],
            ["3. Banana", "9. Cherry"],
            ["0. Apple"],
            ["5. Banana", "5. Banana"]
        ];

        string[] output = Merge(directory, files, maxFilesPerMerge: 2);

        Assert.Equal(
            ["0. Apple", "1. Apple", "2. Apple", "1. Banana", "3. Banana", "5. Banana", "5. Banana", "4. Cherry", "9. Cherry"],
            output);
        Assert.Equal(["output.txt"], Directory.GetFiles(directory.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void Merge_WithNoFiles_WritesEmptyOutput()
    {
        using TemporaryDirectory directory = new();

        Assert.Empty(Merge(directory, [], maxFilesPerMerge: 2));
    }

    [Fact]
    public void Merge_WithOneFile_CopiesItsRecords()
    {
        using TemporaryDirectory directory = new();

        Assert.Equal(["1. a", "2. b"], Merge(directory, [["1. a", "2. b"]], maxFilesPerMerge: 2));
    }

    private static string[] Merge(TemporaryDirectory directory, string[][] files, int maxFilesPerMerge)
    {
        List<string> paths = [];
        for (int index = 0; index < files.Length; index++)
        {
            string path = directory.FilePath($"input-{index}.bin");
            using SortedFileWriter writer = new(path);
            foreach (string content in files[index])
            {
                writer.Write(Record.Parse(content));
            }

            paths.Add(path);
        }

        string outputPath = directory.FilePath("output.txt");
        using (StagedOutputFile output = new(outputPath))
        {
            new SortedFileMerger(directory.Path, maxFilesPerMerge).Merge(paths, output);
            output.Publish();
        }

        return File.ReadAllLines(outputPath);
    }
}
