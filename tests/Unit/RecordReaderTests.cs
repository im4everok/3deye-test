using System.Text;
using LargeFileSorting.Infrastructure.Records;

namespace LargeFileSorting.UnitTests;

/// <summary>
/// <list type="number">
/// <item><description>An oversized Record is rejected as soon as its configured byte limit is crossed.</description></item>
/// </list>
/// </summary>
public sealed class RecordReaderTests
{
    [Fact]
    public void Read_WithOversizedRecord_StopsBeforeReadingRemainder()
    {
        byte[] input = Encoding.UTF8.GetBytes($"1. {new string('x', 2048)}");
        using MemoryStream stream = new(input);
        using RecordReader reader = new(stream, maximumRecordBytes: 32);

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => reader.Read());

        Assert.Contains("memory", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("line 1", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(33, stream.Position);
        Assert.True(stream.Position < input.Length);
    }
}
