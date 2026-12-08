namespace LargeFileSorting.Application.Sorting;

public static class ExternalSorter
{
    public static void Sort(SorterOptions options, string workingDirectory, ISortingFiles files)
    {
        ChunkSortingResult sortingResult = ChunkPipeline.CreateSortedRuns(
            options.InputPath,
            options.MemoryBytes,
            options.WorkerCount,
            workingDirectory,
            files);
        MergeMemoryPlan mergePlan = MergeMemoryPlan.Create(
            options.MemoryBytes,
            options.MergeFanIn,
            sortingResult.RunPaths.Count,
            sortingResult.MaximumRecordBytes);
        List<string> runPaths = MergeIntermediateRuns(
            sortingResult.RunPaths,
            workingDirectory,
            mergePlan.FanIn,
            mergePlan.BufferSize,
            files);
        WriteMergedOutput(runPaths, options.OutputPath, mergePlan.BufferSize, files);
    }

    private static List<string> MergeIntermediateRuns(
        List<string> runPaths,
        string workingDirectory,
        int mergeFanIn,
        int mergeBufferSize,
        ISortingFiles files)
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
                using (ISortedRunWriter writer = files.CreateSortedRunWriter(path, mergeBufferSize))
                {
                    SortedRunMerger.Merge(runPaths.GetRange(start, count), writer.Write, mergeBufferSize, files);
                }

                mergedRuns.Add(path);
            }

            runPaths = mergedRuns;
            level++;
        }

        return runPaths;
    }

    private static void WriteMergedOutput(
        IReadOnlyList<string> runPaths,
        string outputPath,
        int mergeBufferSize,
        ISortingFiles files)
    {
        using ISortingOutput output = files.CreateOutput(outputPath);
        SortedRunMerger.Merge(runPaths, output.Write, mergeBufferSize, files);
        output.Publish();
    }
}
