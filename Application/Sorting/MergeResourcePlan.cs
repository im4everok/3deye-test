namespace LargeFileSorting.Application.Sorting;

public sealed record MergeResourcePlan(int MaxFilesPerMerge, int BufferSize)
{
    public const int MinimumFilesPerMerge = 2;
    private const long MinimumBufferSizeBytes = 1;

    public static MergeResourcePlan Create(
        long memoryBytes,
        int requestedMaxFilesPerMerge,
        int sortedFileCount,
        long maximumRecordBytes)
    {
        if (requestedMaxFilesPerMerge < MinimumFilesPerMerge)
        {
            throw new ArgumentOutOfRangeException(nameof(requestedMaxFilesPerMerge));
        }

        if (sortedFileCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sortedFileCount));
        }

        if (maximumRecordBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumRecordBytes));
        }

        int usefulMaxFilesPerMerge = Math.Min(requestedMaxFilesPerMerge, Math.Max(MinimumFilesPerMerge, sortedFileCount));
        long availableMergeBytes = maximumRecordBytes < memoryBytes
            ? memoryBytes - maximumRecordBytes
            : 0;
        long affordableMaxFilesPerMerge = availableMergeBytes <= MinimumBufferSizeBytes
            ? 0
            : (availableMergeBytes - MinimumBufferSizeBytes) / (maximumRecordBytes + MinimumBufferSizeBytes);
        long selectedMaxFilesPerMerge = Math.Min(usefulMaxFilesPerMerge, affordableMaxFilesPerMerge);
        if (selectedMaxFilesPerMerge < MinimumFilesPerMerge)
        {
            throw new InvalidDataException(
                "Memory is too small to merge two sorted files with their current Records and input/output buffers.");
        }

        int maxFilesPerMerge = (int)selectedMaxFilesPerMerge;
        long inputAndOutputCount = maxFilesPerMerge + 1L;
        long bufferSize = Math.Min(
            FileBuffer.SizeBytes,
            (availableMergeBytes - maxFilesPerMerge * maximumRecordBytes) / inputAndOutputCount);
        if (bufferSize < MinimumBufferSizeBytes)
        {
            throw new InvalidDataException(
                "Memory is too small to merge sorted files with their current Records and input/output buffers.");
        }

        return new MergeResourcePlan(maxFilesPerMerge, (int)bufferSize);
    }
}
