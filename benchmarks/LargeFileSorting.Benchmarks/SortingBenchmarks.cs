using System.Globalization;
using BenchmarkDotNet.Attributes;
using LargeFileSorting.Files;
using LargeFileSorting.Generation;
using LargeFileSorting.Sorting;

namespace LargeFileSorting.Benchmarks;

public abstract class SortingBenchmarkBase
{
    private const int FixtureSeed = 2026;
    private string _runDirectory = string.Empty;
    private string _inputPath = string.Empty;
    private string _iterationDirectory = string.Empty;

    protected abstract int WorkerCount { get; }
    protected abstract long MemoryBytes { get; }
    protected abstract int MaxFilesPerMerge { get; }

    [GlobalSetup]
    public void GenerateFixture()
    {
        long fixtureSizeBytes = long.Parse(
            Environment.GetEnvironmentVariable(BenchmarkRunOptions.FixtureBytesVariable) ??
                throw new InvalidOperationException("The fixture size was not supplied by the benchmark host."),
            CultureInfo.InvariantCulture);
        _runDirectory = Path.Combine(Path.GetTempPath(), $"large-file-sorting-benchmark-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_runDirectory);
        _inputPath = Path.Combine(_runDirectory, "input.txt");

        using StagedOutputFile output = new(_inputPath);
        foreach (string line in new RecordGenerator(FixtureSeed).GenerateLines(fixtureSizeBytes))
        {
            output.WriteLine(line);
        }

        output.Publish();
    }

    [IterationSetup]
    public void CreateIterationDirectory()
    {
        _iterationDirectory = Path.Combine(_runDirectory, $"iteration-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_iterationDirectory);
    }

    [Benchmark]
    public void Sort()
    {
        SorterOptions options = new(
            _inputPath,
            Path.Combine(_iterationDirectory, "output.txt"),
            MemoryBytes,
            WorkerCount,
            _iterationDirectory,
            MaxFilesPerMerge);
        new ExternalSorter(options).Sort();
    }

    [IterationCleanup]
    public void DeleteIterationDirectory()
    {
        Directory.Delete(_iterationDirectory, recursive: true);
    }

    [GlobalCleanup]
    public void DeleteFixture()
    {
        Directory.Delete(_runDirectory, recursive: true);
    }
}

[MemoryDiagnoser]
public class WorkerCountBenchmarks : SortingBenchmarkBase
{
    [Params(1, 2, 4, 8)]
    public int Workers { get; set; }

    protected override int WorkerCount => Workers;
    protected override long MemoryBytes => SorterOptions.DefaultMemoryBytes;
    protected override int MaxFilesPerMerge => SorterOptions.DefaultMaxFilesPerMerge;
}

[MemoryDiagnoser]
public class MemoryBudgetBenchmarks : SortingBenchmarkBase
{
    [Params(64, 256, 1024)]
    public int MemoryMiB { get; set; }

    protected override int WorkerCount => 4;
    protected override long MemoryBytes => (long)MemoryMiB * 1024 * 1024;
    protected override int MaxFilesPerMerge => SorterOptions.DefaultMaxFilesPerMerge;
}

[MemoryDiagnoser]
public class MaxFilesPerMergeBenchmarks : SortingBenchmarkBase
{
    [Params(16, 128)]
    public int FilesPerMerge { get; set; }

    protected override int WorkerCount => 4;
    protected override long MemoryBytes => SorterOptions.DefaultMemoryBytes;
    protected override int MaxFilesPerMerge => FilesPerMerge;
}
