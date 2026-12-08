using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;

namespace LargeFileSorting.Infrastructure.Sorting;

internal sealed class SortedFileReader : ISortedFileReader
{
    private readonly BinaryReader _reader;

    public SortedFileReader(string path, int bufferSize)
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
            _reader = new BinaryReader(stream, SortedFileFormat.StrictUtf8);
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
        return SortedFileFormat.Read(_reader);
    }

    public void Dispose()
    {
        _reader.Dispose();
    }
}
