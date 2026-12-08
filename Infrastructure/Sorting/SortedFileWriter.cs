using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;

namespace LargeFileSorting.Infrastructure.Sorting;

internal sealed class SortedFileWriter : ISortedFileWriter
{
    private readonly BinaryWriter _writer;

    public SortedFileWriter(string path, int bufferSize = FileBuffer.SizeBytes)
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
            _writer = new BinaryWriter(stream, SortedFileFormat.StrictUtf8);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public void Write(Record record)
    {
        WriteFailureSimulation.OnSortedFileRecord();
        SortedFileFormat.Write(_writer, record);
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
