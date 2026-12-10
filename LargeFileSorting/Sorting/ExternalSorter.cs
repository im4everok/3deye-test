using LargeFileSorting.Files;

namespace LargeFileSorting.Sorting;

public sealed class ExternalSorter
{
    private readonly SorterOptions _options;

    public ExternalSorter(SorterOptions options)
    {
        _options = options;
    }

    public void Sort()
    {
        using StagedOutputFile output = new(_options.OutputPath);
        using WorkingDirectory workingDirectory = new(_options.TemporaryDirectory);

        SortedFileSplitter splitter = new(workingDirectory.Path, _options.WorkerCount, _options.MemoryBytes);
        IReadOnlyList<string> sortedFiles = splitter.CreateSortedFiles(_options.InputPath);

        SortedFileMerger merger = new(workingDirectory.Path, _options.MaxFilesPerMerge);
        merger.Merge(sortedFiles, output);

        output.Publish();
    }
}
