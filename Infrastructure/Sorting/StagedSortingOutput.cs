using System.Text;
using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;

namespace LargeFileSorting.Infrastructure.Sorting;

internal sealed class StagedSortingOutput : ISortingOutput
{
    private static readonly UTF8Encoding Utf8 = new(false);
    private readonly string _outputPath;
    private readonly string _stagingPath;
    private StreamWriter? _writer;

    public StagedSortingOutput(string outputPath)
    {
        _outputPath = outputPath;
        string outputDirectory = Path.GetDirectoryName(outputPath) ?? string.Empty;
        _stagingPath = Path.Combine(outputDirectory, $".sorter-{Guid.NewGuid():N}.tmp");
        FileStream stream = new(
            _stagingPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            FileBuffer.SizeBytes,
            FileOptions.SequentialScan);
        try
        {
            _writer = new StreamWriter(stream, Utf8, FileBuffer.SizeBytes) { NewLine = "\n" };
        }
        catch
        {
            stream.Dispose();
            File.Delete(_stagingPath);
            throw;
        }
    }

    public void Write(Record record)
    {
        StreamWriter writer = _writer ?? throw new ObjectDisposedException(nameof(StagedSortingOutput));
        writer.Write(record.OriginalContent);
        WriteFailureSimulation.OnFinalOutputRecord();
        writer.Write('\n');
    }

    public void Publish()
    {
        StreamWriter writer = _writer ?? throw new ObjectDisposedException(nameof(StagedSortingOutput));
        writer.Dispose();
        _writer = null;
        File.Move(_stagingPath, _outputPath);
    }

    public void Dispose()
    {
        _writer?.Dispose();
        _writer = null;
        File.Delete(_stagingPath);
    }
}
