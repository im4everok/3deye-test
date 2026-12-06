namespace Sorter;

internal sealed class Chunk
{
    private const long MaximumEstimatedBytes = 256L * 1024 * 1024;
    private readonly List<Record> _records = [];
    private long _estimatedBytes;

    public IReadOnlyList<Record> Records => _records;

    public void Add(Record record)
    {
        long recordCost = 128L + 2L * ((long)record.Content.Length + record.Text.Length);
        if (_estimatedBytes + recordCost > MaximumEstimatedBytes)
        {
            throw new InvalidDataException("Input exceeds the 256 MB single-Chunk limit.");
        }

        _records.Add(record);
        _estimatedBytes += recordCost;
    }

    public void Sort()
    {
        _records.Sort(RecordComparer.Instance);
    }
}
