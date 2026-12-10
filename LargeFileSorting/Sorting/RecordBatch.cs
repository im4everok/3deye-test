using LargeFileSorting.Records;

namespace LargeFileSorting.Sorting;

internal sealed class RecordBatch
{
    private const long RecordObjectBytes = 40;
    private const long StringObjectBytes = 24;
    private const long ListSlotBytes = 16;
    private const long PerRecordOverheadBytes = RecordObjectBytes + StringObjectBytes + ListSlotBytes;
    private const long MaximumUtf16BytesPerUtf8Byte = sizeof(char);

    private readonly long _capacityBytes;
    private readonly List<Record> _records = [];
    private long _usedBytes;

    public RecordBatch(long capacityBytes)
    {
        _capacityBytes = capacityBytes;
    }

    public int Count => _records.Count;

    public static int MaximumLineBytes(long capacityBytes)
    {
        long lineBytes = (capacityBytes - PerRecordOverheadBytes) / MaximumUtf16BytesPerUtf8Byte;
        return (int)Math.Min(lineBytes, Array.MaxLength);
    }

    public bool CanAdd(Record record)
    {
        return EstimateBytes(record) <= _capacityBytes - _usedBytes;
    }

    public void Add(Record record)
    {
        if (!CanAdd(record))
        {
            throw new InvalidOperationException("Record exceeds the remaining record batch capacity.");
        }

        _records.Add(record);
        _usedBytes += EstimateBytes(record);
    }

    public IReadOnlyList<Record> Sort()
    {
        _records.Sort();
        return _records;
    }

    private static long EstimateBytes(Record record)
    {
        return PerRecordOverheadBytes + sizeof(char) * (long)record.Content.Length;
    }
}
