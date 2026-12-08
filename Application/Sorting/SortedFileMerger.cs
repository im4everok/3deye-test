using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Sorting;

internal static class SortedFileMerger
{
    public static void Merge(
        IReadOnlyList<string> sortedFilePaths,
        Action<Record> writeRecord,
        int bufferSize,
        ISortingFiles files)
    {
        PriorityQueue<ISortedFileReader, Record> queue = new(RecordComparer.Instance);
        List<ISortedFileReader> readers = new(sortedFilePaths.Count);
        try
        {
            foreach (string path in sortedFilePaths)
            {
                ISortedFileReader reader = files.OpenSortedFile(path, bufferSize);
                readers.Add(reader);
                if (reader.Read() is Record currentRecord)
                {
                    queue.Enqueue(reader, currentRecord);
                }
                else
                {
                    CloseAndDelete(reader, readers, files);
                }
            }

            while (queue.TryDequeue(out ISortedFileReader? reader, out Record? currentRecord))
            {
                writeRecord(currentRecord);
                if (reader.Read() is Record nextRecord)
                {
                    queue.Enqueue(reader, nextRecord);
                }
                else
                {
                    CloseAndDelete(reader, readers, files);
                }
            }
        }
        finally
        {
            foreach (ISortedFileReader reader in readers)
            {
                reader.Dispose();
            }
        }
    }

    private static void CloseAndDelete(
        ISortedFileReader reader,
        List<ISortedFileReader> readers,
        ISortingFiles files)
    {
        reader.Dispose();
        readers.Remove(reader);
        files.DeleteSortedFile(reader.Path);
    }
}
