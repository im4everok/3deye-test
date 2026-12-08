using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using LargeFileSorting.Application.Sorting;
using LargeFileSorting.Infrastructure.Sorting;

namespace Sorter.Tests;

public sealed class FirstChanceExceptionTests
{
    [Fact]
    public void Normal_sorted_file_eof_does_not_raise_first_chance_end_of_stream_exceptions()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        File.WriteAllText(inputPath, "1. Apple\n");
        SorterOptions options = new(inputPath, outputPath, 16 * 1024 * 1024, 1, directory.Path, 2);
        using SortingWorkingDirectory workingDirectory = new(directory.Path);
        ConcurrentQueue<Exception> exceptions = new();
        EventHandler<FirstChanceExceptionEventArgs> handler = (_, eventArgs) =>
        {
            if (eventArgs.Exception is EndOfStreamException)
            {
                exceptions.Enqueue(eventArgs.Exception);
            }
        };

        AppDomain.CurrentDomain.FirstChanceException += handler;
        try
        {
            ExternalSorter.Sort(options, workingDirectory.Path, new SortingFiles());
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= handler;
        }

        Assert.Empty(exceptions);
        Assert.Equal("1. Apple\n", File.ReadAllText(outputPath));
    }
}
