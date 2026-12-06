using System.Text;

namespace Sorter;

internal sealed class SortedRunWriter : IDisposable
{
    private const int BufferSize = 64 * 1024;
    private const byte RecordMarker = 1;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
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
            _writer = new BinaryWriter(stream, StrictUtf8);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public void Write(Record record)
    {
        _writer.Write(RecordMarker);
        _writer.Write(record.Number);
        _writer.Write(record.Text);
        _writer.Write(record.Content);
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
