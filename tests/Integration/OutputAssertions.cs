using System.Globalization;
using System.Text;

namespace LargeFileSorting.IntegrationTests;

internal static class OutputAssertions
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static string[] ReadRecords(string outputPath)
    {
        byte[] bytes = File.ReadAllBytes(outputPath);
        Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..], "Output must not start with a UTF-8 BOM.");
        if (bytes.Length == 0)
        {
            return [];
        }

        Assert.Equal((byte)'\n', bytes[^1]);
        string[] records = StrictUtf8.GetString(bytes).Split('\n');
        Assert.Equal(string.Empty, records[^1]);
        return records[..^1];
    }

    public static void AssertOrderingAndMultiset(IEnumerable<string> inputRecords, string outputPath)
    {
        string[] input = inputRecords.ToArray();
        string[] output = ReadRecords(outputPath);
        Assert.Equal(
            input.OrderBy(record => record, StringComparer.Ordinal),
            output.OrderBy(record => record, StringComparer.Ordinal));

        for (int index = 1; index < output.Length; index++)
        {
            Assert.True(
                Compare(output[index - 1], output[index]) <= 0,
                $"Records at positions {index} and {index + 1} are out of order: " +
                $"{output[index - 1]} / {output[index]}");
        }
    }

    private static int Compare(string left, string right)
    {
        (long Number, string Text) leftKey = ParseKey(left);
        (long Number, string Text) rightKey = ParseKey(right);
        int textComparison = StringComparer.Ordinal.Compare(leftKey.Text, rightKey.Text);
        return textComparison != 0 ? textComparison : leftKey.Number.CompareTo(rightKey.Number);
    }

    private static (long Number, string Text) ParseKey(string record)
    {
        int delimiter = record.IndexOf('.', StringComparison.Ordinal);
        Assert.True(delimiter > 0, $"Record has no numeric prefix: {record}");
        int textStart = delimiter + 1;
        if (textStart < record.Length && record[textStart] == ' ')
        {
            textStart++;
        }

        Assert.True(textStart < record.Length, $"Record has no text: {record}");
        long number = long.Parse(record.AsSpan(0, delimiter), NumberStyles.None, CultureInfo.InvariantCulture);
        return (number, record[textStart..]);
    }
}
