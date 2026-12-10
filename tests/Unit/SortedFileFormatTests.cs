using LargeFileSorting.Sorting;
using Record = LargeFileSorting.Records.Record;

namespace LargeFileSorting.UnitTests;

public sealed class SortedFileFormatTests
{
    [Fact]
    public void WriteThenRead_ReturnsEveryRecordUnchanged()
    {
        using TemporaryDirectory directory = new();
        string path = directory.FilePath("sorted.bin");
        Record[] records =
        [
            Record.Parse("0.A"),
            Record.Parse("9223372036854775807. Maximum"),
            Record.Parse("5. Äpfel und 🍎"),
            Record.Parse("6.A.B"),
            Record.Parse($"7. {new string('x', 200_000)}")
        ];

        using (SortedFileWriter writer = new(path))
        {
            foreach (Record record in records)
            {
                writer.Write(record);
            }
        }

        List<Record> read = [];
        using (SortedFileReader reader = new(path))
        {
            while (reader.Read() is Record record)
            {
                read.Add(record);
            }
        }

        Assert.Equal(records.Select(Describe), read.Select(Describe));
    }

    [Fact]
    public void Reader_WhenDisposed_DeletesTheFile()
    {
        using TemporaryDirectory directory = new();
        string path = directory.FilePath("sorted.bin");
        using (SortedFileWriter writer = new(path))
        {
            writer.Write(Record.Parse("1. one"));
        }

        using (SortedFileReader reader = new(path))
        {
            Assert.NotNull(reader.Read());
        }

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Read_FromEmptyFile_ReturnsNull()
    {
        using TemporaryDirectory directory = new();
        string path = directory.FilePath("sorted.bin");
        new SortedFileWriter(path).Dispose();

        using SortedFileReader reader = new(path);

        Assert.Null(reader.Read());
    }

    private static (long, int, string) Describe(Record record)
    {
        return (record.Number, record.TextStart, record.Content);
    }
}
