using System.Text;
using LargeFileSorting.Application.Generation;
using LargeFileSorting.Application.Records;
using LargeFileSorting.Application.Sorting;

namespace LargeFileSorting.Infrastructure.Generation;

public sealed class StagedGenerationOutput : IGenerationOutput
{
    private const int OutputBufferSizeBytes = FileBuffer.SizeBytes;
    private static readonly UTF8Encoding Utf8 = new(false);
    private readonly string _outputPath;
    private readonly string _stagingPath;
    private StreamWriter? _writer;

    public StagedGenerationOutput(string outputPath)
    {
        _outputPath = outputPath;
        string outputDirectory = Path.GetDirectoryName(outputPath) ?? string.Empty;
        _stagingPath = Path.Combine(outputDirectory, $".generator-{Guid.NewGuid():N}.tmp");
        FileStream stream = new(
            _stagingPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            OutputBufferSizeBytes,
            FileOptions.SequentialScan);
        try
        {
            _writer = new StreamWriter(stream, Utf8) { NewLine = "\n" };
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
        StreamWriter writer = _writer ?? throw new ObjectDisposedException(nameof(StagedGenerationOutput));
        writer.Write(record.OriginalContent);
        writer.Write('\n');
    }

    public void Publish()
    {
        StreamWriter writer = _writer ?? throw new ObjectDisposedException(nameof(StagedGenerationOutput));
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
