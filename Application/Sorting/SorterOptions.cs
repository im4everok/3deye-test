namespace LargeFileSorting.Application.Sorting;

public sealed record SorterOptions(
    string InputPath,
    string OutputPath,
    long MemoryBytes,
    int WorkerCount,
    string TemporaryDirectory,
    int MaxFilesPerMerge);
