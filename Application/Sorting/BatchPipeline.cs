using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Sorting;

internal static class BatchPipeline
{
    private const long ReaderAndTransitionBatchSlots = 2;

    public static BatchSortingResult CreateSortedFiles(
        string inputPath,
        long memoryBytes,
        int workerCount,
        string workingDirectory,
        ISortingFiles files)
    {
        int queueCapacity = workerCount;
        long reservedBufferBytes = ((long)workerCount + 1) * FileBuffer.SizeBytes;
        long recordBatchMemoryBytes = memoryBytes - reservedBufferBytes;
        if (recordBatchMemoryBytes <= 0)
        {
            throw new InvalidDataException(
                "Memory is too small for the input buffer and one sorted file writer buffer per worker.");
        }

        long recordBatchSlotCount = checked((long)queueCapacity + workerCount + ReaderAndTransitionBatchSlots);
        long recordBatchAllowance = recordBatchMemoryBytes / recordBatchSlotCount;
        if (recordBatchAllowance <= 0)
        {
            throw new InvalidDataException(
                "Memory is too small for the configured worker count and bounded record batch queue after reserving I/O buffers.");
        }

        return CreateSortedFilesAsync(
            inputPath,
            recordBatchAllowance,
            workerCount,
            queueCapacity,
            workingDirectory,
            files).GetAwaiter().GetResult();
    }

    private static async Task<BatchSortingResult> CreateSortedFilesAsync(
        string inputPath,
        long recordBatchAllowance,
        int workerCount,
        int queueCapacity,
        string workingDirectory,
        ISortingFiles files)
    {
        Channel<BatchWorkItem> channel = Channel.CreateBounded<BatchWorkItem>(new BoundedChannelOptions(queueCapacity)
        {
            SingleWriter = true,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        });
        ConcurrentBag<string> sortedFilePaths = [];
        long observedMaximumRecordBytes = 0;
        using CancellationTokenSource cancellation = new();
        Exception? failure = null;

        async Task ObserveFailures(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception exception)
            {
                if (exception is OperationCanceledException && cancellation.IsCancellationRequested)
                {
                    return;
                }

                if (Interlocked.CompareExchange(ref failure, exception, null) is null)
                {
                    cancellation.Cancel();
                }
            }
        }

        Task[] tasks = new Task[workerCount + 1];
        for (int index = 0; index < workerCount; index++)
        {
            tasks[index] = ObserveFailures(() => Task.Run(() => SortRecordBatchesAsync(
                channel.Reader,
                workingDirectory,
                sortedFilePaths,
                files,
                cancellation.Token)));
        }

        tasks[^1] = ObserveFailures(async () =>
        {
            observedMaximumRecordBytes = await ReadRecordBatchesAsync(
                inputPath,
                recordBatchAllowance,
                channel.Writer,
                files,
                cancellation.Token);
        });
        await Task.WhenAll(tasks);

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return new BatchSortingResult(sortedFilePaths.ToList(), observedMaximumRecordBytes);
    }

    private static async Task<long> ReadRecordBatchesAsync(
        string inputPath,
        long recordBatchAllowance,
        ChannelWriter<BatchWorkItem> writer,
        ISortingFiles files,
        CancellationToken cancellationToken)
    {
        try
        {
            RecordBatch recordBatch = new(recordBatchAllowance);
            long maximumRecordBytes = 0;
            long sortedFileNumber = 0;
            using IRecordReader reader = files.OpenInput(inputPath, RecordMemory.GetMaximumUtf8Bytes(recordBatchAllowance));
            while (reader.Read() is Record record)
            {
                maximumRecordBytes = Math.Max(maximumRecordBytes, RecordMemory.EstimateBytes(record));
                if (!recordBatch.CanAdd(record) && recordBatch.Count > 0)
                {
                    await writer.WriteAsync(new BatchWorkItem(recordBatch, sortedFileNumber++), cancellationToken);
                    recordBatch = new RecordBatch(recordBatchAllowance);
                }

                if (!recordBatch.CanAdd(record))
                {
                    throw new InvalidDataException(
                        $"Line {reader.LineNumber}: Record exceeds the configured record batch memory allowance.");
                }

                recordBatch.Add(record);
            }

            if (recordBatch.Count > 0)
            {
                await writer.WriteAsync(new BatchWorkItem(recordBatch, sortedFileNumber), cancellationToken);
            }

            return maximumRecordBytes;
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private static async Task SortRecordBatchesAsync(
        ChannelReader<BatchWorkItem> reader,
        string workingDirectory,
        ConcurrentBag<string> sortedFilePaths,
        ISortingFiles files,
        CancellationToken cancellationToken)
    {
        await foreach (BatchWorkItem workItem in reader.ReadAllAsync(cancellationToken))
        {
            workItem.RecordBatch.Sort();
            string path = Path.Combine(workingDirectory, $"sorted-{workItem.SortedFileNumber:D12}.bin");
            using (ISortedFileWriter writer = files.CreateSortedFileWriter(path, FileBuffer.SizeBytes))
            {
                foreach (Record record in workItem.RecordBatch.Records)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.Write(record);
                }
            }

            sortedFilePaths.Add(path);
        }
    }

    private sealed record BatchWorkItem(RecordBatch RecordBatch, long SortedFileNumber);
}
