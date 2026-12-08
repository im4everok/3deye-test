using System.Globalization;

namespace LargeFileSorting.Application.Records;

public static class RecordParser
{
    public static Record Parse(string content)
    {
        if (content.Length == 0)
        {
            throw new FormatException("Blank lines are not valid Records.");
        }

        int delimiter = content.IndexOf('.', StringComparison.Ordinal);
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

        string text = content[textStart..];
        return new Record(number, text, content);
    }
}
