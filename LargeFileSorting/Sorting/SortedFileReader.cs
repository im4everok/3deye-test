using LargeFileSorting.Files;
using LargeFileSorting.Records;

namespace LargeFileSorting.Sorting;

internal sealed class SortedFileReader : IDisposable
{
    private readonly FileStream _stream;
    private readonly BinaryReader _reader;
    private readonly long _length;

    public SortedFileReader(string path)
    {
        _stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.None,
            FileBuffer.SizeBytes,
            FileOptions.SequentialScan | FileOptions.DeleteOnClose);
        _reader = new BinaryReader(_stream);
        _length = _stream.Length;
    }

    public Record? Read()
    {
        if (_stream.Position == _length)
        {
            return null;
        }

        long number = _reader.ReadInt64();
        int textStart = _reader.Read7BitEncodedInt();
        string content = _reader.ReadString();
        return new Record(number, content, textStart);
    }

    public void Dispose()
    {
        _reader.Dispose();
    }
}
