using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Threading.Channels;

namespace Sorter;

internal static class ChunkPipeline
{
    private const int BufferSize = 64 * 1024;

    public static List<string> CreateSortedRuns(
        string inputPath,
        long memoryBytes,
        int workerCount,
        string workingDirectory)
    {
        int queueCapacity = workerCount;
        long chunkSlotCount = checked(2L * workerCount + 2);
        long chunkAllowance = memoryBytes / chunkSlotCount;
        if (chunkAllowance <= 0)
        {
            throw new InvalidDataException(
                "Memory is too small for the configured worker count and bounded Chunk queue.");
        }

        return CreateSortedRunsAsync(
            inputPath,
            chunkAllowance,
            workerCount,
            queueCapacity,
            workingDirectory).GetAwaiter().GetResult();
    }

    private static async Task<List<string>> CreateSortedRunsAsync(
        string inputPath,
        long chunkAllowance,
        int workerCount,
        int queueCapacity,
        string workingDirectory)
    {
        Channel<ChunkWorkItem> channel = Channel.CreateBounded<ChunkWorkItem>(new BoundedChannelOptions(queueCapacity)
        {
            SingleWriter = true,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        });
        ConcurrentBag<string> runPaths = [];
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
                cancellation.Token)));
        }

        tasks[^1] = ObserveFailures(() => ReadChunksAsync(
            inputPath,
            chunkAllowance,
            channel.Writer,
            cancellation.Token));
        await Task.WhenAll(tasks);

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return runPaths.ToList();
    }

    private static async Task ReadChunksAsync(
        string inputPath,
        long chunkAllowance,
        ChannelWriter<ChunkWorkItem> writer,
        CancellationToken cancellationToken)
    {
        try
        {
            Chunk chunk = new(chunkAllowance);
            long runNumber = 0;
            using FileStream stream = new(
                inputPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BufferSize,
                FileOptions.SequentialScan);
            RecordReader reader = new(stream);
            while (reader.Read() is Record record)
            {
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
        CancellationToken cancellationToken)
    {
        await foreach (ChunkWorkItem workItem in reader.ReadAllAsync(cancellationToken))
        {
            workItem.Chunk.Sort();
            string path = Path.Combine(workingDirectory, $"run-{workItem.RunNumber:D12}.bin");
            using (SortedRunWriter writer = new(path))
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
