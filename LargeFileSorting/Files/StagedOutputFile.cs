using System.Text;

namespace LargeFileSorting.Files;

public sealed class StagedOutputFile : IDisposable
{
    private static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _outputPath;
    private readonly string _stagingPath;
    private readonly StreamWriter _writer;

    public StagedOutputFile(string outputPath)
    {
        _outputPath = Path.GetFullPath(outputPath);
        if (File.Exists(_outputPath) || Directory.Exists(_outputPath))
        {
            throw new IOException("Output path already exists.");
        }

        string outputDirectory = Path.GetDirectoryName(_outputPath) ??
            throw new IOException("Output directory could not be determined.");
        if (!Directory.Exists(outputDirectory))
        {
            throw new DirectoryNotFoundException("Output directory does not exist.");
        }

        _stagingPath = Path.Combine(outputDirectory, $".{Path.GetFileName(_outputPath)}.{Guid.NewGuid():N}.tmp");
        _writer = new StreamWriter(_stagingPath, Utf8WithoutByteOrderMark, new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            BufferSize = FileBuffer.SizeBytes,
            Options = FileOptions.SequentialScan
        });
    }

    public void WriteLine(string line)
    {
        _writer.Write(line);
        _writer.Write('\n');
    }

    public void Publish()
    {
        _writer.Dispose();
        File.Move(_stagingPath, _outputPath);
    }

    public void Dispose()
    {
        _writer.Dispose();
        File.Delete(_stagingPath);
    }
}
