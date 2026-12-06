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
        string workingDirectory)
    {
        List<string> runPaths = ChunkPipeline.CreateSortedRuns(
            inputPath,
            memoryBytes,
            workerCount,
            workingDirectory);
        WriteMergedOutput(runPaths, outputPath);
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
