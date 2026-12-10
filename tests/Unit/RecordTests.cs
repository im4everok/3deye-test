using LargeFileSorting.Records;
using Record = LargeFileSorting.Records.Record;

namespace LargeFileSorting.UnitTests;

public sealed class RecordTests
{
    [Theory]
    [InlineData("415.Apple", 415, "Apple")]
    [InlineData("1. Apple", 1, "Apple")]
    [InlineData("0.A", 0, "A")]
    [InlineData("9223372036854775807. Maximum", long.MaxValue, "Maximum")]
    [InlineData("5.A.B", 5, "A.B")]
    [InlineData("6. A  B ", 6, "A  B ")]
    [InlineData("7.\tTabbed", 7, "\tTabbed")]
    [InlineData("007. Padded", 7, "Padded")]
    public void Parse_WithValidContent_SplitsNumberAndTextAndKeepsContent(string content, long number, string text)
    {
        Record record = Record.Parse(content);

        Assert.Equal(number, record.Number);
        Assert.Equal(text, record.Text.ToString());
        Assert.Equal(content, record.Content);
    }

    [Theory]
    [InlineData("", "Blank")]
    [InlineData("Apple", "delimiter")]
    [InlineData("1.", "empty")]
    [InlineData("1. ", "empty")]
    [InlineData("1.  Apple", "space")]
    [InlineData("+1. Apple", "non-negative")]
    [InlineData("-1. Apple", "non-negative")]
    [InlineData(" 1. Apple", "non-negative")]
    [InlineData(". Apple", "non-negative")]
    [InlineData("one. Apple", "non-negative")]
    [InlineData("9223372036854775808. Apple", "non-negative")]
    public void Parse_WithMalformedContent_ExplainsReason(string content, string expectedReason)
    {
        FormatException exception = Assert.Throws<FormatException>(() => Record.Parse(content));

        Assert.Contains(expectedReason, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("2. Apple", "1. Banana")]
    [InlineData("1. Apple", "2. Apple")]
    [InlineData("2. Apple", "10.Apple")]
    [InlineData("1. Apple", "1. apple")]
    [InlineData("1. Apple", "1. Apple ")]
    [InlineData("1. Zebra", "1. Äpfel")]
    public void CompareTo_OrdersByOrdinalTextThenNumber(string smaller, string larger)
    {
        Record smallerRecord = Record.Parse(smaller);
        Record largerRecord = Record.Parse(larger);

        Assert.True(smallerRecord.CompareTo(largerRecord) < 0);
        Assert.True(largerRecord.CompareTo(smallerRecord) > 0);
    }

    [Fact]
    public void CompareTo_WithEqualKeysAndDifferentDelimiter_IsEqual()
    {
        Assert.Equal(0, Record.Parse("415.Apple").CompareTo(Record.Parse("415. Apple")));
    }
}
