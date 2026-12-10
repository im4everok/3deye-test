using LargeFileSorting.Files;
using LargeFileSorting.Records;

namespace LargeFileSorting.Sorting;

internal sealed class SortedFileWriter : IDisposable
{
    private readonly BinaryWriter _writer;

    public SortedFileWriter(string path)
    {
        FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, FileBuffer.SizeBytes, FileOptions.SequentialScan);
        _writer = new BinaryWriter(stream);
    }

    public void Write(Record record)
    {
        _writer.Write(record.Number);
        _writer.Write7BitEncodedInt(record.TextStart);
        _writer.Write(record.Content);
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
