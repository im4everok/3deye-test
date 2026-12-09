namespace LargeFileSorting.IntegrationTests;

internal sealed class TemporaryWorkspace : IDisposable
{
    public TemporaryWorkspace()
    {
        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"large-file-sorting-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string FilePath(string fileName)
    {
        return System.IO.Path.Combine(Path, fileName);
    }

    public string DirectoryPath(string directoryName)
    {
        return System.IO.Path.Combine(Path, directoryName);
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
