using System.Text;
using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Infrastructure.Sorting;

internal static class SortedFileFormat
{
    private const byte RecordMarker = 1;
    private const long MaximumLengthPrefixBytes = 5;

    public const long SerializedRecordOverheadBytes = sizeof(byte) + sizeof(long) + 2 * MaximumLengthPrefixBytes;
    public static UTF8Encoding StrictUtf8 { get; } = new(false, true);

    public static void Write(BinaryWriter writer, Record record)
    {
        writer.Write(RecordMarker);
        writer.Write(record.Number);
        writer.Write(record.Text);
        writer.Write(record.OriginalContent);
    }

    public static Record? Read(BinaryReader reader)
    {
        byte marker;
        try
        {
            marker = reader.ReadByte();
        }
        catch (EndOfStreamException)
        {
            return null;
        }

        if (marker != RecordMarker)
        {
            throw new InvalidDataException("A temporary sorted file has an invalid Record marker.");
        }

        try
        {
            long number = reader.ReadInt64();
            string text = reader.ReadString();
            string originalContent = reader.ReadString();
            return new Record(number, text, originalContent);
        }
        catch (Exception exception) when (exception is EndOfStreamException or DecoderFallbackException)
        {
            throw new InvalidDataException("A temporary sorted file contains an incomplete Record.", exception);
        }
    }
}
