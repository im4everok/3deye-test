using LargeFileSorting.Application.Records;
using Record = LargeFileSorting.Application.Records.Record;

namespace Sorter.Tests;

public sealed class RecordParserTests
{
    public static TheoryData<string, long, string> ValidRecords => new()
    {
        { "0.Apple", 0, "Apple" },
        { "1. Apple", 1, "Apple" },
        { "9223372036854775807. Maximum", long.MaxValue, "Maximum" },
        { "7.Some.text.with.dots", 7, "Some.text.with.dots" },
        { "8. internal  and trailing \t ", 8, "internal  and trailing \t " },
        { "10.Ünicode 🍎", 10, "Ünicode 🍎" },
        { "11.\tApple", 11, "\tApple" }
    };

    public static TheoryData<string> MalformedRecords => new()
    {
        { string.Empty },
        { "Apple" },
        { ".Apple" },
        { "1." },
        { "1. " },
        { "1.  Apple" },
        { "+1. Apple" },
        { "-1. Apple" },
        { " 1. Apple" },
        { "1a. Apple" },
        { "9223372036854775808. Apple" }
    };

    [Theory]
    [MemberData(nameof(ValidRecords))]
    public void Valid_record_exposes_keys_and_preserves_content(string content, long number, string text)
    {
        Record record = RecordParser.Parse(content);

        Assert.Equal(number, record.Number);
        Assert.Equal(text, record.Text);
        Assert.Equal(content, record.OriginalContent);
    }

    [Theory]
    [MemberData(nameof(MalformedRecords))]
    public void Malformed_record_has_a_concise_format_error(string content)
    {
        FormatException exception = Assert.Throws<FormatException>(() => RecordParser.Parse(content));

        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
    }
}
