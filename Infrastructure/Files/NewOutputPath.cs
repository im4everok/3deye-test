namespace LargeFileSorting.Infrastructure.Files;

public static class NewOutputPath
{
    public static string Validate(string output)
    {
        string outputPath = Path.GetFullPath(output);
        if (File.Exists(outputPath) || Directory.Exists(outputPath))
        {
            throw new IOException("Output path already exists.");
        }

        string outputDirectory = Path.GetDirectoryName(outputPath) ??
            throw new IOException("Output directory could not be determined.");
        if (!Directory.Exists(outputDirectory))
        {
            throw new DirectoryNotFoundException("Output directory does not exist.");
        }

        return outputPath;
    }
}
