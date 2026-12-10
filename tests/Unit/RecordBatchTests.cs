using LargeFileSorting.Sorting;
using Record = LargeFileSorting.Records.Record;

namespace LargeFileSorting.UnitTests;

public sealed class RecordBatchTests
{
    private const long PerRecordOverheadBytes = 80;

    [Fact]
    public void CanAdd_WhenCapacityHoldsExactlyTwoRecords_RejectsTheThird()
    {
        Record record = Record.Parse("1. abc");
        long recordBytes = PerRecordOverheadBytes + 2 * record.Content.Length;
        RecordBatch batch = new(capacityBytes: 2 * recordBytes);

        batch.Add(record);
        batch.Add(record);

        Assert.Equal(2, batch.Count);
        Assert.False(batch.CanAdd(record));
    }

    [Fact]
    public void Add_WhenRecordDoesNotFit_Throws()
    {
        Record record = Record.Parse("1. abc");
        RecordBatch batch = new(capacityBytes: PerRecordOverheadBytes);

        Assert.Throws<InvalidOperationException>(() => batch.Add(record));
        Assert.Equal(0, batch.Count);
    }

    [Theory]
    [InlineData(80, 0)]
    [InlineData(100, 10)]
    [InlineData(1080, 500)]
    public void MaximumLineBytes_LeavesRoomForOverheadAndUtf16(long capacityBytes, int expectedLineBytes)
    {
        Assert.Equal(expectedLineBytes, RecordBatch.MaximumLineBytes(capacityBytes));
    }

    [Fact]
    public void MaximumLineBytes_WithHugeCapacity_IsLimitedToArrayMaxLength()
    {
        Assert.Equal(Array.MaxLength, RecordBatch.MaximumLineBytes(long.MaxValue));
    }

    [Fact]
    public void Sort_OrdersRecordsByTextThenNumber()
    {
        RecordBatch batch = new(capacityBytes: 10_000);
        foreach (string content in new[] { "2. Banana", "3. Apple", "1. Apple", "0. Cherry" })
        {
            batch.Add(Record.Parse(content));
        }

        Assert.Equal(
            ["1. Apple", "3. Apple", "2. Banana", "0. Cherry"],
            batch.Sort().Select(record => record.Content));
    }
}
