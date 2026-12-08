namespace LargeFileSorting.Infrastructure.Sorting;

public sealed class SortingWorkingDirectory : IDisposable
{
    public SortingWorkingDirectory(string temporaryDirectory)
    {
        Path = System.IO.Path.Combine(temporaryDirectory, $"sorter-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        Directory.Delete(Path, recursive: true);
    }
}
