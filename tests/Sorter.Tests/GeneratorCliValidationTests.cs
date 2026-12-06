using System.Text;

namespace Sorter.Tests;

public sealed class GeneratorCliValidationTests
{
    public static TheoryData<string[]> InvalidArgumentCases => new()
    {
        { [] },
        { new[] { "--output", "{output}" } },
        { new[] { "--size", "128" } },
        { new[] { "--seed", "42", "--size", "128" } },
        { new[] { "--output", "{output}", "--size" } },
        { new[] { "--output", "{output}", "--size", "128", "--unknown", "42" } },
        { new[] { "--output", "{output}", "--output", "other.txt", "--size", "128" } },
        { new[] { "--output", "{output}", "--size", "128", "--size", "256" } },
        { new[] { "--output", "{output}", "--size", "128", "--seed", "42", "--seed", "43" } },
        { new[] { "--output", "", "--size", "128" } },
        { new[] { "--output", " ", "--size", "128" } },
        { new[] { "--output", "{output}", "--size", "" } },
        { new[] { "--output", "{output}", "--size", "many" } },
        { new[] { "--output", "{output}", "--size", "-1" } },
        { new[] { "--output", "{output}", "--size", "1.5" } },
        { new[] { "--output", "{output}", "--size", "9223372036854775808" } },
        { new[] { "--output", "{output}", "--size", "128", "--seed", "random" } },
        { new[] { "--output", "{output}", "--size", "128", "--seed", "2147483648" } }
    };

    [Theory]
    [MemberData(nameof(InvalidArgumentCases))]
    public async Task Invalid_arguments_return_nonzero_and_write_only_diagnostic_output(string[] arguments)
    {
        using var directory = new TemporaryDirectory();
        string outputPath = Path.Combine(directory.Path, "records.txt");
        string[] resolvedArguments = arguments
            .Select(argument => argument == "{output}" ? outputPath : argument)
            .ToArray();

        ConsoleResult result = await GeneratorConsole.RunAsync(resolvedArguments);

        Assert.NotEqual(0, result.ExitCode);
        Assert.NotEqual(string.Empty, result.StandardError);
        Assert.Equal(string.Empty, result.StandardOutput);
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Existing_output_is_rejected_without_modifying_it()
    {
        using var directory = new TemporaryDirectory();
        string outputPath = Path.Combine(directory.Path, "records.txt");
        byte[] originalBytes = Encoding.UTF8.GetBytes("keep this data\n");
        File.WriteAllBytes(outputPath, originalBytes);

        ConsoleResult result = await GeneratorConsole.RunAsync(
            "--output", outputPath,
            "--size", "512",
            "--seed", "42");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("exists", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.StandardOutput);
        Assert.Equal(originalBytes, File.ReadAllBytes(outputPath));
        Assert.Equal([outputPath], Directory.EnumerateFileSystemEntries(directory.Path));
    }

    [Fact]
    public async Task Missing_output_directory_is_rejected_without_creating_directories()
    {
        using var directory = new TemporaryDirectory();
        string outputDirectory = Path.Combine(directory.Path, "missing");
        string outputPath = Path.Combine(outputDirectory, "records.txt");

        ConsoleResult result = await GeneratorConsole.RunAsync(
            "--output", outputPath,
            "--size", "512",
            "--seed", "42");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("directory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.StandardOutput);
        Assert.False(Directory.Exists(outputDirectory));
    }
}
