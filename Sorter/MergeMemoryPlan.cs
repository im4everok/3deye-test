namespace Sorter;

internal sealed record MergeMemoryPlan(int FanIn, int BufferSize)
{
    private const int MaximumBufferSize = 64 * 1024;

    public static MergeMemoryPlan Create(
        long memoryBytes,
        int requestedFanIn,
        int runCount,
        long maximumRecordBytes)
    {
        if (requestedFanIn < 2)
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

        int usefulFanIn = Math.Min(requestedFanIn, Math.Max(2, runCount));
        long availableReaderBytes = maximumRecordBytes < memoryBytes
            ? memoryBytes - maximumRecordBytes
            : 0;
        long affordableFanIn = availableReaderBytes == 0
            ? 0
            : availableReaderBytes / (maximumRecordBytes + 1);
        long selectedFanIn = Math.Min(usefulFanIn, affordableFanIn);
        if (selectedFanIn < 2)
        {
            throw new InvalidDataException(
                "Memory is too small to merge two Sorted Runs with their Record heads and input buffers.");
        }

        int fanIn = (int)selectedFanIn;
        long bufferSize = Math.Min(MaximumBufferSize, availableReaderBytes / fanIn - maximumRecordBytes);
        if (bufferSize <= 0)
        {
            throw new InvalidDataException(
                "Memory is too small to merge Sorted Runs with their Record heads and input buffers.");
        }

        return new MergeMemoryPlan(fanIn, (int)bufferSize);
    }
}
