namespace Sorter;

internal sealed class SortedRunReader : IDisposable
{
    private readonly BinaryReader _reader;

    public SortedRunReader(string path, int bufferSize)
    {
        Path = path;
        FileStream stream = new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize,
            FileOptions.SequentialScan);
        try
        {
            _reader = new BinaryReader(stream, SortedRunFormat.StrictUtf8);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public string Path { get; }

    public Record? Read()
    {
        return SortedRunFormat.Read(_reader);
    }

    public void Dispose()
    {
        _reader.Dispose();
    }
}
