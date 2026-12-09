namespace LargeFileSorting.IntegrationTests;

/// <summary>
/// <list type="number">
/// <item><description>A small generated file completes the Generator-to-Sorter workflow and retains every Record.</description></item>
/// </list>
/// </summary>
public sealed class GeneratorToSorterWorkflowTests
{
    [Fact]
    public async Task Run_WithSmallGeneratedInput_PublishesSortedOutput()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("generated.txt");
        string outputPath = workspace.FilePath("sorted.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);

        ConsoleResult generated = await ConsoleProcess.RunGeneratorAsync(
            "--output", inputPath,
            "--size", "1024",
            "--seed", "2026");
        string[] inputRecords = OutputAssertions.ReadRecords(inputPath);
        byte[] inputBytes = File.ReadAllBytes(inputPath);
        ConsoleResult sorted = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", "200704",
            "--workers", "2",
            "--temp-directory", temporaryParent);

        Assert.True(generated.ExitCode == 0, generated.StandardError);
        Assert.True(sorted.ExitCode == 0, sorted.StandardError);
        Assert.NotEmpty(inputRecords);
        OutputAssertions.AssertOrderingAndMultiset(inputRecords, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
    }
}
