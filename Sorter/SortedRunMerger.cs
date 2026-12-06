namespace Sorter;

internal static class SortedRunMerger
{
    public static void Merge(IReadOnlyList<string> runPaths, Action<Record> writeRecord, int bufferSize)
    {
        PriorityQueue<SortedRunReader, Record> queue = new(RecordComparer.Instance);
        List<SortedRunReader> readers = new(runPaths.Count);
        try
        {
            foreach (string path in runPaths)
            {
                SortedRunReader reader = new(path, bufferSize);
                readers.Add(reader);
                if (reader.Read() is Record first)
                {
                    queue.Enqueue(reader, first);
                }
                else
                {
                    CloseAndDelete(reader, readers);
                }
            }

            while (queue.TryDequeue(out SortedRunReader? reader, out Record? record))
            {
                writeRecord(record);
                if (reader.Read() is Record next)
                {
                    queue.Enqueue(reader, next);
                }
                else
                {
                    CloseAndDelete(reader, readers);
                }
            }
        }
        finally
        {
            foreach (SortedRunReader reader in readers)
            {
                reader.Dispose();
            }
        }
    }

    private static void CloseAndDelete(SortedRunReader reader, List<SortedRunReader> readers)
    {
        reader.Dispose();
        readers.Remove(reader);
        File.Delete(reader.Path);
    }
}
