using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Sorting;

public interface ISortingFiles
{
    IRecordReader OpenInput(string path, long maximumRecordBytes);
    ISortedFileReader OpenSortedFile(string path, int bufferSize);
    ISortedFileWriter CreateSortedFileWriter(string path, int bufferSize);
    ISortingOutput CreateOutput(string path);
    void DeleteSortedFile(string path);
}

public interface IRecordReader : IDisposable
{
    int LineNumber { get; }
    Record? Read();
}

public interface ISortedFileReader : IDisposable
{
    string Path { get; }
    Record? Read();
}

public interface ISortedFileWriter : IDisposable
{
    void Write(Record record);
}

public interface ISortingOutput : IDisposable
{
    void Write(Record record);
    void Publish();
}
