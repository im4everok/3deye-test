using System.Text;
using LargeFileSorting.Application.Records;
using LargeFileSorting.Infrastructure.Records;

namespace Sorter.Tests;

public sealed class RecordReaderTests
{
    [Fact]
    public void Oversized_record_fails_before_the_reader_consumes_the_whole_record()
    {
        byte[] input = Encoding.UTF8.GetBytes($"1. {new string('x', 2048)}");
        using MemoryStream stream = new(input);
        RecordReader reader = new(stream, maximumRecordBytes: 32);

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => reader.Read());

        Assert.Contains("memory", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("line 1", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(stream.Position <= 33, $"The reader consumed {stream.Position} of {input.Length} bytes.");
        Assert.True(stream.Position < input.Length);
    }

    [Fact]
    public void Budget_derived_limit_can_support_records_larger_than_256_mebibytes()
    {
        long maximumRecordBytes = RecordMemory.GetMaximumUtf8Bytes(2L * 1024 * 1024 * 1024);

        Assert.True(maximumRecordBytes > 256L * 1024 * 1024);
    }
}
