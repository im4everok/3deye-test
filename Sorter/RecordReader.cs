using System.Text;

namespace Sorter;

internal sealed class RecordReader(Stream stream)
{
    private const int MaximumRecordBytes = 256 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private int _lineNumber;

    public int LineNumber => _lineNumber;

    public Record? Read()
    {
        using MemoryStream buffer = new();
        bool hasInput = false;
        while (true)
        {
            int next = stream.ReadByte();
            if (next < 0)
            {
                return hasInput ? Decode(buffer) : null;
            }

            if (!hasInput)
            {
                hasInput = true;
                _lineNumber++;
            }

            if (next == '\n')
            {
                byte[] bytes = buffer.GetBuffer();
                if (buffer.Length > 0 && bytes[buffer.Length - 1] == '\r')
                {
                    buffer.SetLength(buffer.Length - 1);
                }

                return Decode(buffer);
            }

            if (buffer.Length == MaximumRecordBytes)
            {
                throw new InvalidDataException($"Line {_lineNumber}: Record exceeds the 256 MB size limit.");
            }

            buffer.WriteByte((byte)next);
        }
    }

    private Record Decode(MemoryStream buffer)
    {
        int offset = _lineNumber == 1 && buffer.Length >= 3 &&
            buffer.GetBuffer()[0] == 0xEF && buffer.GetBuffer()[1] == 0xBB && buffer.GetBuffer()[2] == 0xBF ? 3 : 0;
        string content;
        try
        {
            content = StrictUtf8.GetString(buffer.GetBuffer(), offset, checked((int)buffer.Length) - offset);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException($"Line {_lineNumber}: Input is not valid UTF-8.", exception);
        }

        try
        {
            return RecordParser.Parse(content);
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException($"Line {_lineNumber}: {exception.Message}", exception);
        }
    }
}
