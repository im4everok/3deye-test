using System.Text;

namespace Sorter;

internal static class ExternalSorter
{
    private const int BufferSize = 64 * 1024;

    public static void Sort(
        string inputPath,
        string outputPath,
        long memoryBytes,
        int workerCount,
        string workingDirectory,
        int mergeFanIn)
    {
        int mergeBufferSize = GetMergeBufferSize(memoryBytes, mergeFanIn);
        List<string> runPaths = ChunkPipeline.CreateSortedRuns(
            inputPath,
            memoryBytes,
            workerCount,
            workingDirectory);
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
