using System.Globalization;

namespace LargeFileSorting.Records;

public sealed class Record : IComparable<Record>
{
    public Record(long number, string content, int textStart)
    {
        Number = number;
        Content = content;
        TextStart = textStart;
    }

    public long Number { get; }

    public string Content { get; }

    public int TextStart { get; }

    public ReadOnlySpan<char> Text => Content.AsSpan(TextStart);

    public static Record Parse(string content)
    {
        if (content.Length == 0)
        {
            throw new FormatException("Blank lines are not valid Records.");
        }

        int delimiter = content.IndexOf('.');
        if (delimiter < 0)
        {
            throw new FormatException("Missing dot delimiter.");
        }

        if (!long.TryParse(content.AsSpan(0, delimiter), NumberStyles.None, CultureInfo.InvariantCulture, out long number))
        {
            throw new FormatException("Number must be a non-negative decimal long.");
        }

        int textStart = delimiter + 1;
        if (textStart < content.Length && content[textStart] == ' ')
        {
            textStart++;
        }

        if (textStart < content.Length && content[textStart] == ' ')
        {
            throw new FormatException("Only zero or one space is allowed after the delimiter.");
        }

        if (textStart == content.Length)
        {
            throw new FormatException("Text must not be empty.");
        }

        return new Record(number, content, textStart);
    }

    public int CompareTo(Record? other)
    {
        if (other is null)
        {
            return 1;
        }

        int textComparison = Text.CompareTo(other.Text, StringComparison.Ordinal);
        return textComparison != 0 ? textComparison : Number.CompareTo(other.Number);
    }
}
