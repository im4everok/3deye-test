using System.Text;

namespace Sorter.Tests;

public sealed class SorterCliValidationTests
{
    public static TheoryData<string[]> InvalidArgumentCases => new()
    {
        { [] },
        { new[] { "--input", "input.txt" } },
        { new[] { "--output", "output.txt" } },
        { new[] { "--input", "input.txt", "--output" } },
        { new[] { "--input", "a.txt", "--input", "b.txt" } },
        { new[] { "--workers", "2", "--output", "output.txt" } },
        { new[] { "--input", "", "--output", "output.txt" } }
    };

    public static TheoryData<string> InvalidMemoryValues => new()
    {
        { string.Empty },
        { "0" },
        { "-1" },
        { "1.5" },
        { "not-a-number" },
        { "9223372036854775808" }
    };

    public static TheoryData<string> InvalidWorkerValues => new()
    {
        { string.Empty },
        { "0" },
        { "-1" },
        { "1.5" },
        { "not-a-number" },
        { "2147483648" }
    };

    [Theory]
    [MemberData(nameof(InvalidArgumentCases))]
    public async Task Invalid_arguments_return_nonzero_and_write_only_diagnostic_output(string[] arguments)
    {
        ConsoleResult result = await SorterConsole.RunAsync(arguments);

        Assert.NotEqual(0, result.ExitCode);
        Assert.NotEqual(string.Empty, result.StandardError);
        Assert.Equal(string.Empty, result.StandardOutput);
    }

    [Fact]
    public async Task Missing_input_does_not_create_an_output()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "missing.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("input", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Existing_output_is_rejected_without_modifying_either_file()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes = Encoding.UTF8.GetBytes("2. second\n1. first\n");
        byte[] outputBytes = Encoding.UTF8.GetBytes("keep this output\n");
        File.WriteAllBytes(inputPath, inputBytes);
        File.WriteAllBytes(outputPath, outputBytes);

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("exists", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Equal(outputBytes, File.ReadAllBytes(outputPath));
    }

    [Fact]
    public async Task Input_output_collision_is_rejected_without_modifying_the_input()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "records.txt");
        byte[] inputBytes = Encoding.UTF8.GetBytes("2. second\n1. first\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", inputPath);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("different", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
    }

    [Theory]
    [MemberData(nameof(InvalidMemoryValues))]
    public async Task Invalid_memory_is_rejected_before_processing(string memory)
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes = Encoding.UTF8.GetBytes("1. record\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--memory", memory);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("memory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
    }

    [Theory]
    [MemberData(nameof(InvalidWorkerValues))]
    public async Task Invalid_worker_count_is_rejected_before_processing(string workers)
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes = Encoding.UTF8.GetBytes("1. record\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--workers", workers);

        Assert.NotEqual(0, result.ExitCode);
        Assert.DoesNotContain("unknown option", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("workers", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("positive integer", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Missing_temporary_directory_is_rejected_without_creating_directories()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string temporaryParent = Path.Combine(directory.Path, "missing");
        File.WriteAllText(inputPath, "1. record\n", new UTF8Encoding(false));

        ConsoleResult result = await SorterConsole.RunAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("temporary", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("directory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(temporaryParent));
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task Missing_output_directory_is_rejected_without_creating_directories()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputDirectory = Path.Combine(directory.Path, "missing");
        string outputPath = Path.Combine(outputDirectory, "output.txt");
        File.WriteAllText(inputPath, "1. record\n", new UTF8Encoding(false));

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("directory", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(outputDirectory));
    }
}
