using System.Text;

namespace Sorter;

internal sealed class SortedRunReader : IDisposable
{
    private const byte RecordMarker = 1;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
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
            _reader = new BinaryReader(stream, StrictUtf8);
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
        byte marker;
        try
        {
            marker = _reader.ReadByte();
        }
        catch (EndOfStreamException)
        {
            return null;
        }

        if (marker != RecordMarker)
        {
            throw new InvalidDataException("A temporary Sorted Run has an invalid Record marker.");
        }

        try
        {
            long number = _reader.ReadInt64();
            string text = _reader.ReadString();
            string content = _reader.ReadString();
            return new Record(number, text, content);
        }
        catch (Exception exception) when (exception is EndOfStreamException or DecoderFallbackException)
        {
            throw new InvalidDataException("A temporary Sorted Run contains an incomplete Record.", exception);
        }
    }

    public void Dispose()
    {
        _reader.Dispose();
    }
}
