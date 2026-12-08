using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Sorting;

internal sealed class RecordBatch
{
    private const long CollectionOverheadBytes = 256;
    private readonly long _maximumEstimatedBytes;
    private readonly List<Record> _records = [];
    private long _estimatedBytes = CollectionOverheadBytes;

    public RecordBatch(long maximumEstimatedBytes)
    {
        if (maximumEstimatedBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumEstimatedBytes));
        }

        _maximumEstimatedBytes = maximumEstimatedBytes;
    }

    public int Count => _records.Count;

    public IReadOnlyList<Record> Records => _records;

    public bool CanAdd(Record record)
    {
        return RecordMemory.EstimateBytes(record) <= _maximumEstimatedBytes - _estimatedBytes;
    }

    public void Add(Record record)
    {
        if (!CanAdd(record))
        {
            throw new InvalidDataException("Record exceeds the configured record batch memory allowance.");
        }

        _records.Add(record);
        _estimatedBytes += RecordMemory.EstimateBytes(record);
    }

    public void Sort()
    {
        _records.Sort(RecordComparer.Instance);
    }
}
