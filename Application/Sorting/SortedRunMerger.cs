using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Sorting;

internal static class SortedRunMerger
{
    public static void Merge(
        IReadOnlyList<string> runPaths,
        Action<Record> writeRecord,
        int bufferSize,
        ISortingFiles files)
    {
        PriorityQueue<ISortedRunReader, Record> queue = new(RecordComparer.Instance);
        List<ISortedRunReader> readers = new(runPaths.Count);
        try
        {
            foreach (string path in runPaths)
            {
                ISortedRunReader reader = files.OpenSortedRun(path, bufferSize);
                readers.Add(reader);
                if (reader.Read() is Record first)
                {
                    queue.Enqueue(reader, first);
                }
                else
                {
                    CloseAndDelete(reader, readers, files);
                }
            }

            while (queue.TryDequeue(out ISortedRunReader? reader, out Record? record))
            {
                writeRecord(record);
                if (reader.Read() is Record next)
                {
                    queue.Enqueue(reader, next);
                }
                else
                {
                    CloseAndDelete(reader, readers, files);
                }
            }
        }
        finally
        {
            foreach (ISortedRunReader reader in readers)
            {
                reader.Dispose();
            }
        }
    }

    private static void CloseAndDelete(
        ISortedRunReader reader,
        List<ISortedRunReader> readers,
        ISortingFiles files)
    {
        reader.Dispose();
        readers.Remove(reader);
        files.DeleteSortedRun(reader.Path);
    }
}
