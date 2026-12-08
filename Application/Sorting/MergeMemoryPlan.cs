namespace LargeFileSorting.Application.Sorting;

public sealed record MergeMemoryPlan(int FanIn, int BufferSize)
{
    public const int MinimumFanIn = 2;
    private const long MinimumBufferSizeBytes = 1;

    public static MergeMemoryPlan Create(
        long memoryBytes,
        int requestedFanIn,
        int runCount,
        long maximumRecordBytes)
    {
        if (requestedFanIn < MinimumFanIn)
        {
            throw new ArgumentOutOfRangeException(nameof(requestedFanIn));
        }

        if (runCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(runCount));
        }

        if (maximumRecordBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumRecordBytes));
        }

        int usefulFanIn = Math.Min(requestedFanIn, Math.Max(MinimumFanIn, runCount));
        long availableMergeBytes = maximumRecordBytes < memoryBytes
            ? memoryBytes - maximumRecordBytes
            : 0;
        long affordableFanIn = availableMergeBytes <= MinimumBufferSizeBytes
            ? 0
            : (availableMergeBytes - MinimumBufferSizeBytes) / (maximumRecordBytes + MinimumBufferSizeBytes);
        long selectedFanIn = Math.Min(usefulFanIn, affordableFanIn);
        if (selectedFanIn < MinimumFanIn)
        {
            throw new InvalidDataException(
                "Memory is too small to merge two Sorted Runs with their Record heads and input/output buffers.");
        }

        int fanIn = (int)selectedFanIn;
        long inputAndOutputCount = fanIn + 1L;
        long bufferSize = Math.Min(
            FileBuffer.SizeBytes,
            (availableMergeBytes - fanIn * maximumRecordBytes) / inputAndOutputCount);
        if (bufferSize < MinimumBufferSizeBytes)
        {
            throw new InvalidDataException(
                "Memory is too small to merge Sorted Runs with their Record heads and input/output buffers.");
        }

        return new MergeMemoryPlan(fanIn, (int)bufferSize);
    }
}
