using LargeFileSorting.Application.Sorting;

namespace Sorter.Tests;

public sealed class MergeResourcePlanTests
{
    [Fact]
    public void Current_records_and_input_and_output_buffers_stay_within_memory()
    {
        const long memoryBytes = 10_000;
        const long maximumRecordBytes = 1_000;

        MergeResourcePlan plan = MergeResourcePlan.Create(
            memoryBytes,
            requestedMaxFilesPerMerge: 128,
            sortedFileCount: 20,
            maximumRecordBytes);

        Assert.InRange(plan.MaxFilesPerMerge, 2, 9);
        Assert.True(plan.BufferSize > 0);
        long estimatedBytes = (plan.MaxFilesPerMerge + 1L) * (maximumRecordBytes + plan.BufferSize);
        Assert.True(estimatedBytes <= memoryBytes, $"Estimated merge memory was {estimatedBytes} bytes.");
    }

    [Fact]
    public void Memory_that_cannot_hold_two_current_records_and_input_buffers_fails_clearly()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => MergeResourcePlan.Create(
            memoryBytes: 2_000,
            requestedMaxFilesPerMerge: 128,
            sortedFileCount: 20,
            maximumRecordBytes: 1_000));

        Assert.Contains("memory", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("merge", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
