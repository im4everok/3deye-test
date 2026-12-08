using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;

namespace LargeFileSorting.Infrastructure.Sorting;

internal sealed class SortedRunWriter : ISortedRunWriter
{
    private readonly BinaryWriter _writer;

    public SortedRunWriter(string path, int bufferSize = FileBuffer.SizeBytes)
    {
        FileStream stream = new(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize,
            FileOptions.SequentialScan);
        try
        {
            _writer = new BinaryWriter(stream, SortedRunFormat.StrictUtf8);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public void Write(Record record)
    {
        WriteFailureSimulation.OnSortedRunRecord();
        SortedRunFormat.Write(_writer, record);
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
