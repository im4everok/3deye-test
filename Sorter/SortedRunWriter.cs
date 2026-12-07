namespace Sorter;

internal sealed class SortedRunWriter : IDisposable
{
    private const int BufferSize = 64 * 1024;
    private readonly BinaryWriter _writer;

    public SortedRunWriter(string path, int bufferSize = BufferSize)
    {
        FileStream stream = new(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize,
            FileOptions.SequentialScan);
        try
        {
            _writer = new BinaryWriter(stream, SortedRunFormat.StrictUtf8);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public void Write(Record record)
    {
        WriteFailureSimulation.OnSortedRunRecord();
        SortedRunFormat.Write(_writer, record);
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
