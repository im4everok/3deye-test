using LargeFileSorting.Application.Sorting;

namespace Sorter.Tests;

public sealed class MergeMemoryPlanTests
{
    [Fact]
    public void Record_heads_and_input_and_output_buffers_stay_within_memory()
    {
        const long memoryBytes = 10_000;
        const long maximumRecordBytes = 1_000;

        MergeMemoryPlan plan = MergeMemoryPlan.Create(
            memoryBytes,
            requestedFanIn: 128,
            runCount: 20,
            maximumRecordBytes);

        Assert.InRange(plan.FanIn, 2, 9);
        Assert.True(plan.BufferSize > 0);
        long estimatedBytes = (plan.FanIn + 1L) * (maximumRecordBytes + plan.BufferSize);
        Assert.True(estimatedBytes <= memoryBytes, $"Estimated merge memory was {estimatedBytes} bytes.");
    }

    [Fact]
    public void Memory_that_cannot_hold_two_record_heads_and_input_buffers_fails_clearly()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => MergeMemoryPlan.Create(
            memoryBytes: 2_000,
            requestedFanIn: 128,
            runCount: 20,
            maximumRecordBytes: 1_000));

        Assert.Contains("memory", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("merge", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
