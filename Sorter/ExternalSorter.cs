using System.Text;

namespace Sorter;

internal static class ExternalSorter
{
    private const int BufferSize = 64 * 1024;

    public static void Sort(string inputPath, string outputPath, long memoryBytes, string workingDirectory)
    {
        List<string> runPaths = CreateSortedRuns(inputPath, memoryBytes, workingDirectory);
        WriteMergedOutput(runPaths, outputPath);
    }

    private static List<string> CreateSortedRuns(string inputPath, long memoryBytes, string workingDirectory)
    {
        List<string> runPaths = [];
        Chunk chunk = new(memoryBytes);
        using FileStream stream = new(
            inputPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.SequentialScan);
        RecordReader reader = new(stream);
        while (reader.Read() is Record record)
        {
            if (!chunk.CanAdd(record) && chunk.Count > 0)
            {
                runPaths.Add(WriteSortedRun(chunk, workingDirectory, runPaths.Count));
                chunk = new Chunk(memoryBytes);
            }

            if (!chunk.CanAdd(record))
            {
                throw new InvalidDataException(
                    $"Line {reader.LineNumber}: Record exceeds the configured Chunk memory allowance.");
            }

            chunk.Add(record);
        }

        if (chunk.Count > 0)
        {
            runPaths.Add(WriteSortedRun(chunk, workingDirectory, runPaths.Count));
        }

        return runPaths;
    }

    private static string WriteSortedRun(Chunk chunk, string workingDirectory, int runNumber)
    {
        chunk.Sort();
        string path = Path.Combine(workingDirectory, $"run-{runNumber:D12}.bin");
        using SortedRunWriter writer = new(path);
        foreach (Record record in chunk.Records)
        {
            writer.Write(record);
        }

        return path;
    }

    private static void WriteMergedOutput(IReadOnlyList<string> runPaths, string outputPath)
    {
        string outputDirectory = Path.GetDirectoryName(outputPath)!;
        string stagingPath = Path.Combine(outputDirectory, $".sorter-{Guid.NewGuid():N}.tmp");
        bool stagingCreated = false;
        try
        {
            using (FileStream stream = new(
                stagingPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.SequentialScan))
            {
                stagingCreated = true;
                using StreamWriter writer = new(stream, new UTF8Encoding(false), BufferSize) { NewLine = "\n" };
                SortedRunMerger.Merge(runPaths, writer);
            }

            File.Move(stagingPath, outputPath);
        }
        finally
        {
            if (stagingCreated)
            {
                File.Delete(stagingPath);
            }
        }
    }
}
