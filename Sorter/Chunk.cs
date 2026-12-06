namespace Sorter;

internal sealed class Chunk
{
    private const long CollectionOverheadBytes = 256;
    private readonly long _maximumEstimatedBytes;
    private readonly List<Record> _records = [];
    private long _estimatedBytes = CollectionOverheadBytes;

    public Chunk(long maximumEstimatedBytes)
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
        return EstimateRecordBytes(record) <= _maximumEstimatedBytes - _estimatedBytes;
    }

    public void Add(Record record)
    {
        if (!CanAdd(record))
        {
            throw new InvalidDataException("Record exceeds the configured Chunk memory allowance.");
        }

        _records.Add(record);
        _estimatedBytes += EstimateRecordBytes(record);
    }

    public void Sort()
    {
        _records.Sort(RecordComparer.Instance);
    }

    private static long EstimateRecordBytes(Record record)
    {
        return 128L + 2L * ((long)record.Content.Length + record.Text.Length);
    }
}
