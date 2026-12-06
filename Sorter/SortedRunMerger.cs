namespace Sorter;

internal static class SortedRunMerger
{
    public static void Merge(IReadOnlyList<string> runPaths, TextWriter output)
    {
        PriorityQueue<SortedRunReader, Record> queue = new(RecordComparer.Instance);
        List<SortedRunReader> readers = new(runPaths.Count);
        try
        {
            foreach (string path in runPaths)
            {
                SortedRunReader reader = new(path);
                readers.Add(reader);
                if (reader.Read() is Record first)
                {
                    queue.Enqueue(reader, first);
                }
            }

            while (queue.TryDequeue(out SortedRunReader? reader, out Record? record))
            {
                output.Write(record.Content);
                output.Write('\n');
                if (reader.Read() is Record next)
                {
                    queue.Enqueue(reader, next);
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
}
