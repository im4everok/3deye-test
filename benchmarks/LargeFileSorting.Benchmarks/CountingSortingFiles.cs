using System.Collections.Concurrent;
using System.Globalization;
using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;
using LargeFileSorting.Infrastructure.Sorting;

namespace LargeFileSorting.Benchmarks;

internal sealed class CountingSortingFiles(SortingFiles inner) : ISortingFiles
{
    private readonly ConcurrentDictionary<int, byte> _mergePasses = new();
    private long _logicalBytesRead;
    private long _logicalBytesWritten;
    private int _initialSortedFileCount;
    private int _intermediateSortedFileCount;

    public IRecordReader OpenInput(string path, long maximumRecordBytes)
    {
        long length = new FileInfo(path).Length;
        return new CountingRecordReader(inner.OpenInput(path, maximumRecordBytes), () => AddRead(length));
    }

    public ISortedFileReader OpenSortedFile(string path, int bufferSize)
    {
        long length = new FileInfo(path).Length;
        return new CountingSortedFileReader(inner.OpenSortedFile(path, bufferSize), () => AddRead(length));
    }

    public ISortedFileWriter CreateSortedFileWriter(string path, int bufferSize)
    {
        if (TryGetMergePass(path, out int pass))
        {
            Interlocked.Increment(ref _intermediateSortedFileCount);
            _mergePasses.TryAdd(pass, 0);
        }
        else
        {
            Interlocked.Increment(ref _initialSortedFileCount);
        }

        return new CountingSortedFileWriter(
            inner.CreateSortedFileWriter(path, bufferSize),
            path,
            AddWritten);
    }

    public ISortingOutput CreateOutput(string path)
    {
        return new CountingSortingOutput(inner.CreateOutput(path), path, AddWritten);
    }

    public void DeleteSortedFile(string path)
    {
        inner.DeleteSortedFile(path);
    }

    public SortingMeasurement GetMeasurement(TimeSpan elapsed, TimeSpan processorTime)
    {
        return new SortingMeasurement(
            elapsed,
            processorTime,
            Interlocked.Read(ref _logicalBytesRead),
            Interlocked.Read(ref _logicalBytesWritten),
            Volatile.Read(ref _initialSortedFileCount),
            Volatile.Read(ref _intermediateSortedFileCount),
            _mergePasses.Count);
    }

    private void AddRead(long bytes)
    {
        Interlocked.Add(ref _logicalBytesRead, bytes);
    }

    private void AddWritten(long bytes)
    {
        Interlocked.Add(ref _logicalBytesWritten, bytes);
    }

    private static bool TryGetMergePass(string path, out int pass)
    {
        pass = 0;
        string fileName = Path.GetFileName(path);
        string[] parts = fileName.Split('-');
        return parts.Length == 4 &&
            parts[0] == "merge" &&
            parts[1] == "pass" &&
            int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out pass);
    }

    private sealed class CountingRecordReader(IRecordReader inner, Action recordBytes) : IRecordReader
    {
        private int _disposed;

        public int LineNumber => inner.LineNumber;

        public Record? Read() => inner.Read();

        public void Dispose()
        {
            inner.Dispose();
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                recordBytes();
            }
        }
    }

    private sealed class CountingSortedFileReader(ISortedFileReader inner, Action recordBytes) : ISortedFileReader
    {
        private int _disposed;

        public string Path => inner.Path;

        public Record? Read() => inner.Read();

        public void Dispose()
        {
            inner.Dispose();
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                recordBytes();
            }
        }
    }

    private sealed class CountingSortedFileWriter(
        ISortedFileWriter inner,
        string path,
        Action<long> recordBytes) : ISortedFileWriter
    {
        private int _disposed;

        public void Write(Record record) => inner.Write(record);

        public void Dispose()
        {
            inner.Dispose();
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                recordBytes(new FileInfo(path).Length);
            }
        }
    }

    private sealed class CountingSortingOutput(
        ISortingOutput inner,
        string path,
        Action<long> recordBytes) : ISortingOutput
    {
        private int _published;

        public void Write(Record record) => inner.Write(record);

        public void Publish()
        {
            inner.Publish();
            if (Interlocked.Exchange(ref _published, 1) == 0)
            {
                recordBytes(new FileInfo(path).Length);
            }
        }

        public void Dispose() => inner.Dispose();
    }
}
