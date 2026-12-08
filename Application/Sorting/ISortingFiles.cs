using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Sorting;

public interface ISortingFiles
{
    IRecordReader OpenInput(string path, long maximumRecordBytes);
    ISortedRunReader OpenSortedRun(string path, int bufferSize);
    ISortedRunWriter CreateSortedRunWriter(string path, int bufferSize);
    ISortingOutput CreateOutput(string path);
    void DeleteSortedRun(string path);
}

public interface IRecordReader : IDisposable
{
    int LineNumber { get; }
    Record? Read();
}

public interface ISortedRunReader : IDisposable
{
    string Path { get; }
    Record? Read();
}

public interface ISortedRunWriter : IDisposable
{
    void Write(Record record);
}

public interface ISortingOutput : IDisposable
{
    void Write(Record record);
    void Publish();
}
