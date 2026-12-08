namespace LargeFileSorting.Application.Sorting;

internal sealed record ChunkSortingResult(List<string> RunPaths, long MaximumRecordBytes);
