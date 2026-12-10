namespace LargeFileSorting.Sorting;

internal sealed class WorkingDirectory : IDisposable
{
    public WorkingDirectory(string parentDirectory)
    {
        Path = System.IO.Path.Combine(parentDirectory, $"sorter-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        Directory.Delete(Path, recursive: true);
    }
}
