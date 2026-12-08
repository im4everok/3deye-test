namespace LargeFileSorting.Application.Sorting;

internal sealed record BatchSortingResult(List<string> SortedFilePaths, long MaximumRecordBytes);
