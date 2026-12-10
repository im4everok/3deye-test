using LargeFileSorting.Files;
using LargeFileSorting.Records;

namespace LargeFileSorting.Sorting;

internal sealed class SortedFileMerger
{
    private readonly string _workingDirectory;
    private readonly int _maxFilesPerMerge;
    private int _mergedFileCount;

    public SortedFileMerger(string workingDirectory, int maxFilesPerMerge)
    {
        _workingDirectory = workingDirectory;
        _maxFilesPerMerge = maxFilesPerMerge;
    }

    public void Merge(IReadOnlyList<string> sortedFiles, StagedOutputFile output)
    {
        while (sortedFiles.Count > _maxFilesPerMerge)
        {
            sortedFiles = [.. sortedFiles.Chunk(_maxFilesPerMerge).Select(MergeIntoSortedFile)];
        }

        MergeInto(sortedFiles, record => output.WriteLine(record.Content));
    }

    private string MergeIntoSortedFile(string[] group)
    {
        if (group.Length == 1)
        {
            return group[0];
        }

        string path = Path.Combine(_workingDirectory, $"merged-{++_mergedFileCount:D6}.bin");
        using SortedFileWriter writer = new(path);
        MergeInto(group, writer.Write);
        return path;
    }

    private static void MergeInto(IReadOnlyList<string> sortedFiles, Action<Record> write)
    {
        List<SortedFileReader> readers = new(sortedFiles.Count);
        try
        {
            PriorityQueue<SortedFileReader, Record> currentRecords = new(sortedFiles.Count);
            foreach (string path in sortedFiles)
            {
                SortedFileReader reader = new(path);
                readers.Add(reader);
                EnqueueNextRecord(currentRecords, reader);
            }

            while (currentRecords.TryDequeue(out SortedFileReader? reader, out Record? smallest))
            {
                write(smallest);
                EnqueueNextRecord(currentRecords, reader);
            }
        }
        finally
        {
            foreach (SortedFileReader reader in readers)
            {
                reader.Dispose();
            }
        }
    }

    private static void EnqueueNextRecord(PriorityQueue<SortedFileReader, Record> currentRecords, SortedFileReader reader)
    {
        if (reader.Read() is Record next)
        {
            currentRecords.Enqueue(reader, next);
        }
        else
        {
            reader.Dispose();
        }
    }
}
