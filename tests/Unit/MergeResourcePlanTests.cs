using LargeFileSorting.Application.Sorting;

namespace LargeFileSorting.UnitTests;

/// <summary>
/// <list type="number">
/// <item><description>A merge plan accounts for CurrentRecords and every input and output buffer within memory.</description></item>
/// <item><description>Budgets that cannot merge two SortedFiles are rejected.</description></item>
/// </list>
/// </summary>
public sealed class MergeResourcePlanTests
{
    [Fact]
    public void Create_WithLimitedMemory_AccountsRecordsAndBuffers()
    {
        const long memoryBytes = 10_000;
        const long maximumRecordBytes = 1_000;

        MergeResourcePlan plan = MergeResourcePlan.Create(
            memoryBytes,
            requestedMaxFilesPerMerge: 128,
            sortedFileCount: 20,
            maximumRecordBytes);

        Assert.Equal(new MergeResourcePlan(8, 111), plan);
        long currentAndInFlightRecordBytes = (plan.MaxFilesPerMerge + 1L) * maximumRecordBytes;
        long inputAndOutputBufferBytes = (plan.MaxFilesPerMerge + 1L) * plan.BufferSize;
        Assert.Equal(9_999, currentAndInFlightRecordBytes + inputAndOutputBufferBytes);
        Assert.True(currentAndInFlightRecordBytes + inputAndOutputBufferBytes <= memoryBytes);
    }

    [Theory]
    [InlineData(2_000)]
    [InlineData(3_002)]
    public void Create_WithImpossibleMemory_RejectsMerge(long memoryBytes)
    {
        const long maximumRecordBytes = 1_000;

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => MergeResourcePlan.Create(
            memoryBytes,
            requestedMaxFilesPerMerge: 128,
            sortedFileCount: 20,
            maximumRecordBytes));

        Assert.Contains("memory", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("merge", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
