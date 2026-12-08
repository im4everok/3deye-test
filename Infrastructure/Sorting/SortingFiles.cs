using LargeFileSorting.Application.Sorting;
using LargeFileSorting.Infrastructure.Records;

namespace LargeFileSorting.Infrastructure.Sorting;

public sealed class SortingFiles : ISortingFiles
{
    public IRecordReader OpenInput(string path, long maximumRecordBytes)
    {
        FileStream stream = new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            FileBuffer.SizeBytes,
            FileOptions.SequentialScan);
        try
        {
            return new RecordReader(stream, maximumRecordBytes);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public ISortedRunReader OpenSortedRun(string path, int bufferSize)
    {
        return new SortedRunReader(path, bufferSize);
    }

    public ISortedRunWriter CreateSortedRunWriter(string path, int bufferSize)
    {
        return new SortedRunWriter(path, bufferSize);
    }

    public ISortingOutput CreateOutput(string path)
    {
        return new StagedSortingOutput(path);
    }

    public void DeleteSortedRun(string path)
    {
        File.Delete(path);
    }
}
