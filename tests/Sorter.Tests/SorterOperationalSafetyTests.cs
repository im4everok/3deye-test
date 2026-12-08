using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Sorter.Tests;

public sealed class SorterOperationalSafetyTests
{
    private const uint SetSparseControlCode = 0x000900C4;

    [Fact]
    public async Task Likely_insufficient_space_is_reported_before_processing_and_preserves_input()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] prefix = Encoding.UTF8.GetBytes("not-a-record\n");
        string driveRoot = Path.GetPathRoot(directory.Path) ??
            throw new InvalidOperationException("The test directory has no drive root.");
        long availableFreeSpace = new DriveInfo(driveRoot).AvailableFreeSpace;
        long inputLength = availableFreeSpace > long.MaxValue - prefix.Length
            ? long.MaxValue
            : availableFreeSpace + prefix.Length;
        using (FileStream stream = new(inputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            MarkAsSparse(stream);
            stream.Write(prefix);
            stream.SetLength(Math.Max(prefix.Length + 1L, inputLength));
        }

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("free space", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
        using (FileStream stream = new(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(inputLength, stream.Length);
            byte[] actualPrefix = new byte[prefix.Length];
            stream.ReadExactly(actualPrefix);
            Assert.Equal(prefix, actualPrefix);
        }
    }

    [Fact]
    public async Task Concurrent_publication_preserves_existing_output_and_cleans_the_losing_sort()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] input = Enumerable.Range(0, 200)
            .Select(index => $"{199 - index}.same")
            .ToArray();
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input) + '\n');
        File.WriteAllBytes(inputPath, inputBytes);
        string[] arguments =
        [
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "200704",
            "--workers", "2",
            "--temp-directory", temporaryParent,
            "--max-files-per-merge", "2"
        ];

        ConsoleResult[] results = await Task.WhenAll(
            SorterConsole.RunAsync(arguments),
            SorterConsole.RunAsync(arguments));

        Assert.Equal(1, results.Count(result => result.ExitCode == 0));
        ConsoleResult failed = Assert.Single(results, result => result.ExitCode != 0);
        Assert.Contains("exists", failed.StandardError, StringComparison.OrdinalIgnoreCase);
        SortedOutput.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
    }

    [Fact]
    public async Task Simulated_sorted_file_write_failure_preserves_input_and_cleans_all_partial_work()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', Enumerable.Range(0, 40)
            .Select(index => $"{40 - index}.record-{index}")) + '\n');
        File.WriteAllBytes(inputPath, inputBytes);
        Dictionary<string, string> environment = new()
        {
            ["SORTER_TEST_FAIL_SORTED_FILE_WRITE"] = "1"
        };

        ConsoleResult result = await SorterConsole.RunAsync(
            environment,
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "335872",
            "--workers", "4",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("simulated", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sorted file", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("write", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
    }

    [Fact]
    public async Task Simulated_final_output_write_failure_does_not_publish_partial_output()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes("2. second\n1. first\n3. third\n");
        File.WriteAllBytes(inputPath, inputBytes);
        Dictionary<string, string> environment = new()
        {
            ["SORTER_TEST_FAIL_FINAL_OUTPUT_WRITE"] = "1"
        };

        ConsoleResult result = await SorterConsole.RunAsync(
            environment,
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "133120",
            "--workers", "1",
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("simulated", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("output", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("write", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
    }

    [Fact]
    public async Task Input_open_failure_preserves_input_and_cleans_all_partial_work()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes("2. second\n1. first\n");
        File.WriteAllBytes(inputPath, inputBytes);

        using FileStream inputLock = new(inputPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.NotEqual(string.Empty, result.StandardError);
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.GetFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(directory.Path, ".sorter-*.tmp"));
        inputLock.Position = 0;
        byte[] actualInput = new byte[inputBytes.Length];
        inputLock.ReadExactly(actualInput);
        Assert.Equal(inputBytes, actualInput);
    }

    private static void MarkAsSparse(FileStream stream)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        if (!DeviceIoControl(
            stream.SafeFileHandle,
            SetSparseControlCode,
            IntPtr.Zero,
            0,
            IntPtr.Zero,
            0,
            out _,
            IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device,
        uint controlCode,
        IntPtr inputBuffer,
        uint inputBufferSize,
        IntPtr outputBuffer,
        uint outputBufferSize,
        out uint bytesReturned,
        IntPtr overlapped);
}
