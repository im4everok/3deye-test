namespace LargeFileSorting.Application.Sorting;

public static class ExternalSorter
{
    public static void Sort(SorterOptions options, string workingDirectory, ISortingFiles files)
    {
        BatchSortingResult sortingResult = BatchPipeline.CreateSortedFiles(
            options.InputPath,
            options.MemoryBytes,
            options.WorkerCount,
            workingDirectory,
            files);
        MergeResourcePlan resourcePlan = MergeResourcePlan.Create(
            options.MemoryBytes,
            options.MaxFilesPerMerge,
            sortingResult.SortedFilePaths.Count,
            sortingResult.MaximumRecordBytes);
        List<string> sortedFilePaths = MergeIntermediateSortedFiles(
            sortingResult.SortedFilePaths,
            workingDirectory,
            resourcePlan.MaxFilesPerMerge,
            resourcePlan.BufferSize,
            files);
        WriteMergedOutput(sortedFilePaths, options.OutputPath, resourcePlan.BufferSize, files);
    }

    private static List<string> MergeIntermediateSortedFiles(
        List<string> sortedFilePaths,
        string workingDirectory,
        int maxFilesPerMerge,
        int mergeBufferSize,
        ISortingFiles files)
    {
        int pass = 0;
        while (sortedFilePaths.Count > maxFilesPerMerge)
        {
            List<string> mergedSortedFiles = [];
            for (int start = 0; start < sortedFilePaths.Count; start += maxFilesPerMerge)
            {
                int count = Math.Min(maxFilesPerMerge, sortedFilePaths.Count - start);
                if (count == 1)
                {
                    mergedSortedFiles.Add(sortedFilePaths[start]);
                    continue;
                }

                string path = Path.Combine(workingDirectory, $"merge-pass-{pass:D6}-{mergedSortedFiles.Count:D12}.bin");
                using (ISortedFileWriter writer = files.CreateSortedFileWriter(path, mergeBufferSize))
                {
                    SortedFileMerger.Merge(sortedFilePaths.GetRange(start, count), writer.Write, mergeBufferSize, files);
                }

                mergedSortedFiles.Add(path);
            }

            sortedFilePaths = mergedSortedFiles;
            pass++;
        }

        return sortedFilePaths;
    }

    private static void WriteMergedOutput(
        IReadOnlyList<string> sortedFilePaths,
        string outputPath,
        int mergeBufferSize,
        ISortingFiles files)
    {
        using ISortingOutput output = files.CreateOutput(outputPath);
        SortedFileMerger.Merge(sortedFilePaths, output.Write, mergeBufferSize, files);
        output.Publish();
    }
}
