using System.Globalization;
using System.Text;

namespace LargeFileSorting.Benchmarks;

internal sealed record SortingMeasurement(
    TimeSpan Elapsed,
    TimeSpan ProcessorTime,
    long LogicalBytesRead,
    long LogicalBytesWritten,
    int InitialSortedFileCount,
    int IntermediateSortedFileCount,
    int MergePassCount);

internal static class BenchmarkCsvReporter
{
    private const string Header = "Benchmark,Invocation,FixtureBytes,Workers,MemoryMiB,MaxFilesPerMerge,ElapsedMilliseconds,ProcessorMilliseconds,LogicalBytesRead,LogicalBytesWritten,InitialSortedFiles,IntermediateSortedFiles,MergePasses";

    public static void Create(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Header + Environment.NewLine, new UTF8Encoding(false));
    }

    public static void Append(
        string path,
        string benchmark,
        int invocation,
        long fixtureBytes,
        int workers,
        long memoryBytes,
        int maxFilesPerMerge,
        SortingMeasurement measurement)
    {
        string[] fields =
        [
            benchmark,
            invocation.ToString(CultureInfo.InvariantCulture),
            fixtureBytes.ToString(CultureInfo.InvariantCulture),
            workers.ToString(CultureInfo.InvariantCulture),
            (memoryBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture),
            maxFilesPerMerge.ToString(CultureInfo.InvariantCulture),
            measurement.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture),
            measurement.ProcessorTime.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture),
            measurement.LogicalBytesRead.ToString(CultureInfo.InvariantCulture),
            measurement.LogicalBytesWritten.ToString(CultureInfo.InvariantCulture),
            measurement.InitialSortedFileCount.ToString(CultureInfo.InvariantCulture),
            measurement.IntermediateSortedFileCount.ToString(CultureInfo.InvariantCulture),
            measurement.MergePassCount.ToString(CultureInfo.InvariantCulture)
        ];
        File.AppendAllText(path, string.Join(',', fields) + Environment.NewLine, new UTF8Encoding(false));
    }
}
