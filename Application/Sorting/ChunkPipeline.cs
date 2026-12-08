using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Sorting;

internal static class ChunkPipeline
{
    private const long ReaderAndTransitionChunkSlots = 2;

    public static ChunkSortingResult CreateSortedRuns(
        string inputPath,
        long memoryBytes,
        int workerCount,
        string workingDirectory,
        ISortingFiles files)
    {
        int queueCapacity = workerCount;
        long reservedBufferBytes = ((long)workerCount + 1) * FileBuffer.SizeBytes;
        long chunkMemoryBytes = memoryBytes - reservedBufferBytes;
        if (chunkMemoryBytes <= 0)
        {
            throw new InvalidDataException(
                "Memory is too small for the input buffer and one Sorted Run writer buffer per worker.");
        }

        long chunkSlotCount = checked((long)queueCapacity + workerCount + ReaderAndTransitionChunkSlots);
        long chunkAllowance = chunkMemoryBytes / chunkSlotCount;
        if (chunkAllowance <= 0)
        {
            throw new InvalidDataException(
                "Memory is too small for the configured worker count and bounded Chunk queue after reserving I/O buffers.");
        }

        return CreateSortedRunsAsync(
            inputPath,
            chunkAllowance,
            workerCount,
            queueCapacity,
            workingDirectory,
            files).GetAwaiter().GetResult();
    }

    private static async Task<ChunkSortingResult> CreateSortedRunsAsync(
        string inputPath,
        long chunkAllowance,
        int workerCount,
        int queueCapacity,
        string workingDirectory,
        ISortingFiles files)
    {
        Channel<ChunkWorkItem> channel = Channel.CreateBounded<ChunkWorkItem>(new BoundedChannelOptions(queueCapacity)
        {
            SingleWriter = true,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        });
        ConcurrentBag<string> runPaths = [];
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
            tasks[index] = ObserveFailures(() => Task.Run(() => SortChunksAsync(
                channel.Reader,
                workingDirectory,
                runPaths,
                files,
                cancellation.Token)));
        }

        tasks[^1] = ObserveFailures(async () =>
        {
            observedMaximumRecordBytes = await ReadChunksAsync(
                inputPath,
                chunkAllowance,
                channel.Writer,
                files,
                cancellation.Token);
        });
        await Task.WhenAll(tasks);

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return new ChunkSortingResult(runPaths.ToList(), observedMaximumRecordBytes);
    }

    private static async Task<long> ReadChunksAsync(
        string inputPath,
        long chunkAllowance,
        ChannelWriter<ChunkWorkItem> writer,
        ISortingFiles files,
        CancellationToken cancellationToken)
    {
        try
        {
            Chunk chunk = new(chunkAllowance);
            long maximumRecordBytes = 0;
            long runNumber = 0;
            using IRecordReader reader = files.OpenInput(inputPath, RecordMemory.GetMaximumUtf8Bytes(chunkAllowance));
            while (reader.Read() is Record record)
            {
                maximumRecordBytes = Math.Max(maximumRecordBytes, RecordMemory.EstimateBytes(record));
                if (!chunk.CanAdd(record) && chunk.Count > 0)
                {
                    await writer.WriteAsync(new ChunkWorkItem(chunk, runNumber++), cancellationToken);
                    chunk = new Chunk(chunkAllowance);
                }

                if (!chunk.CanAdd(record))
                {
                    throw new InvalidDataException(
                        $"Line {reader.LineNumber}: Record exceeds the configured Chunk memory allowance.");
                }

                chunk.Add(record);
            }

            if (chunk.Count > 0)
            {
                await writer.WriteAsync(new ChunkWorkItem(chunk, runNumber), cancellationToken);
            }

            return maximumRecordBytes;
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private static async Task SortChunksAsync(
        ChannelReader<ChunkWorkItem> reader,
        string workingDirectory,
        ConcurrentBag<string> runPaths,
        ISortingFiles files,
        CancellationToken cancellationToken)
    {
        await foreach (ChunkWorkItem workItem in reader.ReadAllAsync(cancellationToken))
        {
            workItem.Chunk.Sort();
            string path = Path.Combine(workingDirectory, $"run-{workItem.RunNumber:D12}.bin");
            using (ISortedRunWriter writer = files.CreateSortedRunWriter(path, FileBuffer.SizeBytes))
            {
                foreach (Record record in workItem.Chunk.Records)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.Write(record);
                }
            }

            runPaths.Add(path);
        }
    }

    private sealed record ChunkWorkItem(Chunk Chunk, long RunNumber);
}
