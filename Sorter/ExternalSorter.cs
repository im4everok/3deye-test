using System.Text;

namespace Sorter;

internal static class ExternalSorter
{
    private const int BufferSize = 64 * 1024;

    public static void Sort(
        string inputPath,
        string outputPath,
        long memoryBytes,
        string workingDirectory,
        int mergeFanIn)
    {
        int mergeBufferSize = GetMergeBufferSize(memoryBytes, mergeFanIn);
        List<string> runPaths = CreateSortedRuns(inputPath, memoryBytes, workingDirectory);
        runPaths = MergeIntermediateRuns(runPaths, workingDirectory, mergeFanIn, mergeBufferSize);
        WriteMergedOutput(runPaths, outputPath, mergeBufferSize);
    }

    private static int GetMergeBufferSize(long memoryBytes, int mergeFanIn)
    {
        if (mergeFanIn < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(mergeFanIn));
        }

        long bufferSize = Math.Min((long)BufferSize, memoryBytes / mergeFanIn);
        if (bufferSize == 0)
        {
            throw new ArgumentException("Memory must provide at least one byte for each merge input buffer.");
        }

        return (int)bufferSize;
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

    private static List<string> MergeIntermediateRuns(
        List<string> runPaths,
        string workingDirectory,
        int mergeFanIn,
        int mergeBufferSize)
    {
        int level = 0;
        while (runPaths.Count > mergeFanIn)
        {
            List<string> mergedRuns = [];
            for (int start = 0; start < runPaths.Count; start += mergeFanIn)
            {
                int count = Math.Min(mergeFanIn, runPaths.Count - start);
                if (count == 1)
                {
                    mergedRuns.Add(runPaths[start]);
                    continue;
                }

                string path = Path.Combine(workingDirectory, $"merge-{level:D6}-{mergedRuns.Count:D12}.bin");
                using (SortedRunWriter writer = new(path, mergeBufferSize))
                {
                    SortedRunMerger.Merge(runPaths.GetRange(start, count), writer.Write, mergeBufferSize);
                }

                mergedRuns.Add(path);
            }

            runPaths = mergedRuns;
            level++;
        }

        return runPaths;
    }

    private static void WriteMergedOutput(IReadOnlyList<string> runPaths, string outputPath, int mergeBufferSize)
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
                SortedRunMerger.Merge(
                    runPaths,
                    record =>
                    {
                        writer.Write(record.Content);
                        writer.Write('\n');
                    },
                    mergeBufferSize);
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
