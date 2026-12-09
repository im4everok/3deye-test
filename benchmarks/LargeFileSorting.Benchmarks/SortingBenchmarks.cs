using System.Diagnostics;
using System.Globalization;
using BenchmarkDotNet.Attributes;
using LargeFileSorting.Application.Generation;
using LargeFileSorting.Application.Sorting;
using LargeFileSorting.Infrastructure.Generation;
using LargeFileSorting.Infrastructure.Sorting;

namespace LargeFileSorting.Benchmarks;

public abstract class SortingBenchmarkBase
{
    private const int FixtureSeed = 2026;
    private string _runDirectory = string.Empty;
    private string _inputPath = string.Empty;
    private string _iterationDirectory = string.Empty;
    private string _outputPath = string.Empty;
    private string _temporaryDirectory = string.Empty;
    private string _resultsPath = string.Empty;
    private CountingSortingFiles _files = null!;
    private SortingMeasurement? _measurement;
    private int _invocation;

    protected abstract int WorkerCount { get; }
    protected abstract long MemoryBytes { get; }
    protected abstract int MaxFilesPerMerge { get; }

    [GlobalSetup]
    public void GenerateFixture()
    {
        long fixtureSizeBytes = long.Parse(
            Environment.GetEnvironmentVariable(BenchmarkEnvironment.FixtureBytesVariable) ??
                throw new InvalidOperationException("The fixture size was not supplied by the benchmark host."),
            CultureInfo.InvariantCulture);
        _resultsPath = Environment.GetEnvironmentVariable(BenchmarkEnvironment.ResultsPathVariable) ??
            throw new InvalidOperationException("The result path was not supplied by the benchmark host.");
        _runDirectory = Path.Combine(
            Path.GetTempPath(),
            $"large-file-sorting-benchmark-{GetBenchmarkName()}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_runDirectory);
        _inputPath = Path.Combine(_runDirectory, "input.txt");
        try
        {
            using StagedGenerationOutput output = new(_inputPath);
            RecordGenerator.Generate(new GeneratorOptions(_inputPath, fixtureSizeBytes, FixtureSeed), output);
        }
        catch
        {
            Directory.Delete(_runDirectory, recursive: true);
            throw;
        }
    }

    [IterationSetup]
    public void CreateIterationWorkspace()
    {
        _invocation++;
        _measurement = null;
        _iterationDirectory = Path.Combine(_runDirectory, $"iteration-{_invocation:D3}-{Guid.NewGuid():N}");
        _temporaryDirectory = Path.Combine(_iterationDirectory, "temp");
        _outputPath = Path.Combine(_iterationDirectory, "output.txt");
        Directory.CreateDirectory(_temporaryDirectory);
        _files = new CountingSortingFiles(new SortingFiles());
    }

    [Benchmark]
    public void Sort()
    {
        SorterOptions options = new(
            _inputPath,
            _outputPath,
            MemoryBytes,
            WorkerCount,
            _temporaryDirectory,
            MaxFilesPerMerge);
        using Process process = Process.GetCurrentProcess();
        TimeSpan processorStart = process.TotalProcessorTime;
        Stopwatch stopwatch = Stopwatch.StartNew();
        ExternalSorter.Sort(options, _temporaryDirectory, _files);
        stopwatch.Stop();
        _measurement = _files.GetMeasurement(stopwatch.Elapsed, process.TotalProcessorTime - processorStart);
    }

    [IterationCleanup]
    public void ReportAndCleanIteration()
    {
        try
        {
            if (_measurement is not null)
            {
                BenchmarkCsvReporter.Append(
                    _resultsPath,
                    GetBenchmarkName(),
                    _invocation,
                    new FileInfo(_inputPath).Length,
                    WorkerCount,
                    MemoryBytes,
                    MaxFilesPerMerge,
                    _measurement);
            }
        }
        finally
        {
            if (Path.GetDirectoryName(_iterationDirectory) != _runDirectory)
            {
                throw new InvalidOperationException("The iteration workspace is outside its benchmark fixture directory.");
            }

            Directory.Delete(_iterationDirectory, recursive: true);
        }
    }

    [GlobalCleanup]
    public void DeleteFixture()
    {
        Directory.Delete(_runDirectory, recursive: true);
    }

    private string GetBenchmarkName()
    {
        Type type = GetType();
        return type.BaseType is { } baseType && baseType != typeof(SortingBenchmarkBase)
            ? baseType.Name
            : type.Name;
    }
}

[MemoryDiagnoser]
public class WorkerCountBenchmarks : SortingBenchmarkBase
{
    [Params(1, 2, 4, 8)]
    public int Workers { get; set; }

    protected override int WorkerCount => Workers;
    protected override long MemoryBytes => 256L * 1024 * 1024;
    protected override int MaxFilesPerMerge => 128;
}

[MemoryDiagnoser]
public class MemoryBudgetBenchmarks : SortingBenchmarkBase
{
    [Params(64, 256, 1024)]
    public int MemoryMiB { get; set; }

    protected override int WorkerCount => 4;
    protected override long MemoryBytes => (long)MemoryMiB * 1024 * 1024;
    protected override int MaxFilesPerMerge => 128;
}

[MemoryDiagnoser]
public class MaxFilesPerMergeBenchmarks : SortingBenchmarkBase
{
    [Params(16, 128)]
    public int FilesPerMerge { get; set; }

    protected override int WorkerCount => 4;
    protected override long MemoryBytes => 256L * 1024 * 1024;
    protected override int MaxFilesPerMerge => FilesPerMerge;
}
