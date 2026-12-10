using System.Text;
using LargeFileSorting.Records;
using Record = LargeFileSorting.Records.Record;

namespace LargeFileSorting.UnitTests;

public sealed class RecordReaderTests
{
    [Fact]
    public void Read_WithByteOrderMarkCrlfAndUnterminatedLastLine_ReturnsEveryRecordContent()
    {
        byte[] input = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("2. Banana\r\n1.Apple\n3. Cherry")];

        Assert.Equal(["2. Banana", "1.Apple", "3. Cherry"], ReadAll(input));
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF })]
    public void Read_WithNoRecords_ReturnsNothing(byte[] input)
    {
        Assert.Empty(ReadAll(input));
    }

    [Fact]
    public void Read_WithLineLongerThanReadBuffer_ReturnsWholeLine()
    {
        string text = new('x', 200_000);

        Assert.Equal([$"1. {text}", "2. y"], ReadAll(Encoding.UTF8.GetBytes($"1. {text}\n2. y\n")));
    }

    [Fact]
    public void Read_WithInvalidUtf8_ReportsLineNumber()
    {
        byte[] input = [.. Encoding.UTF8.GetBytes("1. first\n2. "), 0xFF, (byte)'\n'];

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => ReadAll(input));

        Assert.Contains("Line 2", exception.Message);
        Assert.Contains("UTF-8", exception.Message);
    }

    [Fact]
    public void Read_WithBlankLine_ReportsLineNumber()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(
            () => ReadAll(Encoding.UTF8.GetBytes("1. first\n\n3. third\n")));

        Assert.Contains("Line 2", exception.Message);
        Assert.Contains("Blank", exception.Message);
    }

    [Fact]
    public void Read_WithOversizedRecord_StopsBeforeReadingWholeInput()
    {
        byte[] input = Encoding.UTF8.GetBytes($"1. {new string('x', 1_000_000)}");
        using MemoryStream stream = new(input);
        using RecordReader reader = new(stream, maximumLineBytes: 32);

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => reader.Read());

        Assert.Contains("Line 1", exception.Message);
        Assert.Contains("memory", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(stream.Position < input.Length);
    }

    private static List<string> ReadAll(byte[] input)
    {
        using RecordReader reader = new(new MemoryStream(input), maximumLineBytes: int.MaxValue);
        List<string> contents = [];
        while (reader.Read() is Record record)
        {
            contents.Add(record.Content);
        }

        return contents;
    }
}
