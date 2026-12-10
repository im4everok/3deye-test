using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using LargeFileSorting.Records;

namespace LargeFileSorting.Sorting;

internal sealed class SortedFileSplitter
{
    private readonly string _workingDirectory;
    private readonly int _workerCount;
    private readonly long _batchCapacityBytes;
    private int _sortedFileCount;

    public SortedFileSplitter(string workingDirectory, int workerCount, long memoryBytes)
    {
        _workingDirectory = workingDirectory;
        _workerCount = workerCount;
        _batchCapacityBytes = memoryBytes / workerCount;
        if (RecordBatch.MaximumLineBytes(_batchCapacityBytes) <= 0)
        {
            throw new ArgumentException("Memory is too small to give every worker a record batch.");
        }
    }

    public IReadOnlyList<string> CreateSortedFiles(string inputPath)
    {
        ConcurrentBag<string> sortedFiles = [];
        try
        {
            // 1 worker reads at a time, but many can sort/write sorted file. 
            // worker count - how many threads can sort and write in parllel
            // noBuffering - keeps memory about workers*batchSize, as only 1 batch is read at a time
            Parallel.ForEach(
                Partitioner.Create(ReadBatches(inputPath), EnumerablePartitionerOptions.NoBuffering),
                new ParallelOptions { MaxDegreeOfParallelism = _workerCount },
                batch => sortedFiles.Add(WriteSortedFile(batch)));
        }
        catch (AggregateException exception)
        {
            ExceptionDispatchInfo.Throw(exception.InnerExceptions[0]);
        }

        return [.. sortedFiles];
    }

    private IEnumerable<RecordBatch> ReadBatches(string inputPath)
    {
        using RecordReader reader = RecordReader.Open(inputPath, RecordBatch.MaximumLineBytes(_batchCapacityBytes));
        RecordBatch batch = new(_batchCapacityBytes);
        while (reader.Read() is Record record)
        {
            if (!batch.CanAdd(record))
            {
                yield return batch;
                batch = new RecordBatch(_batchCapacityBytes);
            }

            batch.Add(record);
        }

        if (batch.Count > 0)
        {
            yield return batch;
        }
    }

    private string WriteSortedFile(RecordBatch batch)
    {
        int fileNumber = Interlocked.Increment(ref _sortedFileCount);
        string path = Path.Combine(_workingDirectory, $"sorted-{fileNumber:D6}.bin");
        using SortedFileWriter writer = new(path);
        foreach (Record record in batch.Sort())
        {
            writer.Write(record);
        }

        return path;
    }
}
