using System.Text;
using LargeFileSorting.Files;

namespace LargeFileSorting.Records;

internal sealed class RecordReader : IDisposable
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly byte[] Utf8ByteOrderMark = [0xEF, 0xBB, 0xBF];

    private readonly Stream _stream;
    private readonly int _maximumLineBytes;
    private readonly byte[] _readBuffer = new byte[FileBuffer.SizeBytes];
    private int _readPosition;
    private int _readLength;
    private byte[] _line = new byte[256];
    private int _lineLength;

    public RecordReader(Stream stream, int maximumLineBytes)
    {
        _stream = stream;
        _maximumLineBytes = maximumLineBytes;
    }

    public long LineNumber { get; private set; }

    public static RecordReader Open(string path, int maximumLineBytes)
    {
        FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0, FileOptions.SequentialScan);
        return new RecordReader(stream, maximumLineBytes);
    }

    public Record? Read()
    {
        _lineLength = 0;
        bool lineStarted = false;
        while (true)
        {
            if (_readPosition == _readLength && !FillReadBuffer())
            {
                return lineStarted ? ParseFinalLine() : null;
            }

            if (!lineStarted)
            {
                lineStarted = true;
                LineNumber++;
            }

            ReadOnlySpan<byte> available = _readBuffer.AsSpan(_readPosition, _readLength - _readPosition);
            int newline = available.IndexOf((byte)'\n');
            if (newline < 0)
            {
                AppendToLine(available);
                _readPosition = _readLength;
                continue;
            }

            AppendToLine(available[..newline]);
            _readPosition += newline + 1;
            return Parse(LineContent());
        }
    }

    public void Dispose()
    {
        _stream.Dispose();
    }

    private bool FillReadBuffer()
    {
        _readLength = _stream.Read(_readBuffer);
        _readPosition = 0;
        return _readLength > 0;
    }

    private void AppendToLine(ReadOnlySpan<byte> bytes)
    {
        int requiredLength = _lineLength + bytes.Length;
        if (requiredLength > _maximumLineBytes)
        {
            throw new InvalidDataException(
                $"Line {LineNumber}: Record exceeds the configured record batch memory allowance.");
        }

        if (requiredLength > _line.Length)
        {
            Array.Resize(ref _line, Math.Min(Math.Max(requiredLength, _line.Length * 2), _maximumLineBytes));
        }

        bytes.CopyTo(_line.AsSpan(_lineLength));
        _lineLength = requiredLength;
    }

    private Record? ParseFinalLine()
    {
        ReadOnlySpan<byte> content = LineContent();
        bool fileContainsOnlyByteOrderMark = LineNumber == 1 && content.IsEmpty && _lineLength == Utf8ByteOrderMark.Length;
        return fileContainsOnlyByteOrderMark ? null : Parse(content);
    }

    private ReadOnlySpan<byte> LineContent()
    {
        ReadOnlySpan<byte> line = _line.AsSpan(0, _lineLength);
        if (LineNumber == 1 && line.StartsWith(Utf8ByteOrderMark))
        {
            line = line[Utf8ByteOrderMark.Length..];
        }

        return line.EndsWith((byte)'\r') ? line[..^1] : line;
    }

    private Record Parse(ReadOnlySpan<byte> content)
    {
        string text;
        try
        {
            text = StrictUtf8.GetString(content);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException($"Line {LineNumber}: Input is not valid UTF-8.", exception);
        }

        try
        {
            return Record.Parse(text);
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException($"Line {LineNumber}: {exception.Message}", exception);
        }
    }
}
