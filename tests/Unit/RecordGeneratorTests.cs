using System.Text;
using LargeFileSorting.Generation;
using LargeFileSorting.Records;
using Record = LargeFileSorting.Records.Record;

namespace LargeFileSorting.UnitTests;

public sealed class RecordGeneratorTests
{
    [Fact]
    public void GenerateLines_WritesParsablePairsWithSharedText()
    {
        string[] lines = [.. new RecordGenerator(seed: 7).GenerateLines(maximumBytes: 64 * 1024)];

        Assert.NotEmpty(lines);
        Assert.Equal(0, lines.Length % 2);
        foreach (string[] pair in lines.Chunk(2))
        {
            Record first = Record.Parse(pair[0]);
            Record second = Record.Parse(pair[1]);
            Assert.Equal(first.Text.ToString(), second.Text.ToString());
            Assert.Equal($"{first.Number}. {first.Text}", pair[0]);
        }
    }

    [Theory]
    [InlineData(100)]
    [InlineData(4096)]
    [InlineData(65_537)]
    public void GenerateLines_StaysWithinMaximumBytes(long maximumBytes)
    {
        long writtenBytes = new RecordGenerator(seed: 11)
            .GenerateLines(maximumBytes)
            .Sum(line => Encoding.UTF8.GetByteCount(line) + 1L);

        Assert.InRange(writtenBytes, 1, maximumBytes);
    }

    [Fact]
    public void GenerateLines_WithSameSeed_IsReproducible()
    {
        Assert.Equal(
            new RecordGenerator(seed: 42).GenerateLines(8192),
            new RecordGenerator(seed: 42).GenerateLines(8192));
    }

    [Fact]
    public void GenerateLines_WithSizeTooSmallForPair_Throws()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(
            () => new RecordGenerator(seed: 42).GenerateLines(maximumBytes: 10).ToList());

        Assert.Contains("pair", exception.Message);
    }
}
