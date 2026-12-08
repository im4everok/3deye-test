using System.Text;
using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;

namespace LargeFileSorting.Infrastructure.Records;

internal sealed class RecordReader(Stream stream, long maximumRecordBytes) : IRecordReader
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly byte[] Utf8Preamble = Encoding.UTF8.GetPreamble();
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
                if (!hasInput)
                {
                    return null;
                }

                int contentOffset = GetContentOffset(buffer);
                return contentOffset == buffer.Length ? null : Decode(buffer, contentOffset);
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

                return Decode(buffer, GetContentOffset(buffer));
            }

            if (buffer.Length >= maximumRecordBytes)
            {
                throw new InvalidDataException(
                    $"Line {_lineNumber}: Record exceeds the configured record batch memory allowance.");
            }

            buffer.WriteByte((byte)next);
        }
    }

    public void Dispose()
    {
        stream.Dispose();
    }

    private int GetContentOffset(MemoryStream buffer)
    {
        if (_lineNumber != 1 || buffer.Length < Utf8Preamble.Length)
        {
            return 0;
        }

        return Utf8Preamble.AsSpan().SequenceEqual(buffer.GetBuffer().AsSpan(0, Utf8Preamble.Length))
            ? Utf8Preamble.Length
            : 0;
    }

    private Record Decode(MemoryStream buffer, int offset)
    {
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
