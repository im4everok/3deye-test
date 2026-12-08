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

    public ISortedFileReader OpenSortedFile(string path, int bufferSize)
    {
        return new SortedFileReader(path, bufferSize);
    }

    public ISortedFileWriter CreateSortedFileWriter(string path, int bufferSize)
    {
        return new SortedFileWriter(path, bufferSize);
    }

    public ISortingOutput CreateOutput(string path)
    {
        return new StagedSortingOutput(path);
    }

    public void DeleteSortedFile(string path)
    {
        File.Delete(path);
    }
}
