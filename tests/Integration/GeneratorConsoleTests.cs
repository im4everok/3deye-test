using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LargeFileSorting.IntegrationTests;

public sealed class GeneratorConsoleTests
{
    public static TheoryData<string[], string> InvalidArguments => new()
    {
        { [], "usage" },
        { new[] { "--output", "{output}" }, "'--size' is required" },
        { new[] { "--size", "128" }, "'--output' is required" },
        { new[] { "--output", "{output}", "--size" }, "usage" },
        { new[] { "--output", "{output}", "--size", "128", "--unknown", "42" }, "unknown option" },
        { new[] { "--output", "{output}", "--output", "other.txt", "--size", "128" }, "more than once" },
        { new[] { "--output", "{output}", "--size", "128", "--size", "256" }, "more than once" },
        { new[] { "--output", "{output}", "--size", "128", "--seed", "42", "--seed", "43" }, "more than once" },
        { new[] { "--output", "{output}", "--size", "-1" }, "size" },
        { new[] { "--output", "{output}", "--size", "1.5" }, "size" },
        { new[] { "--output", "{output}", "--size", "many" }, "size" },
        { new[] { "--output", "{output}", "--size", "9223372036854775808" }, "size" },
        { new[] { "--output", "{output}", "--size", "128", "--seed", "random" }, "seed" },
        { new[] { "--output", "{output}", "--size", "128", "--seed", "2147483648" }, "seed" }
    };

    public static TheoryData<string, string> UnsafePaths => new()
    {
        { "existing-file", "exists" },
        { "existing-directory", "exists" },
        { "missing-parent", "directory" }
    };

    [Fact]
    public async Task Generate_WithValidArguments_WritesCanonicalPairs()
    {
        using TemporaryWorkspace workspace = new();
        string outputPath = workspace.FilePath("records.txt");
        const int sizeBytes = 4096;

        ConsoleResult result = await ConsoleProcess.RunGeneratorAsync(
            "--output", outputPath,
            "--size", sizeBytes.ToString(CultureInfo.InvariantCulture),
            "--seed", "123");

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal("Seed: 123" + Environment.NewLine, result.StandardOutput);
        byte[] bytes = File.ReadAllBytes(outputPath);
        Assert.NotEmpty(bytes);
        Assert.True(bytes.Length <= sizeBytes);
        Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..]);
        Assert.DoesNotContain((byte)'\r', bytes);
        Assert.Equal((byte)'\n', bytes[^1]);
        string[] records = OutputAssertions.ReadRecords(outputPath);
        Assert.True(records.Length >= 8, $"Expected several pairs but found {records.Length / 2}.");
        Assert.Equal(0, records.Length % 2);
        bool hasIndependentNumbers = false;
        for (int index = 0; index < records.Length; index += 2)
        {
            (long firstNumber, string firstText) = ParseCanonicalRecord(records[index]);
            (long secondNumber, string secondText) = ParseCanonicalRecord(records[index + 1]);
            Assert.Equal(firstText, secondText);
            hasIndependentNumbers |= firstNumber != secondNumber;
        }

        Assert.True(hasIndependentNumbers, "Every duplicate-text pair had identical numbers.");
        Assert.Equal(
            records.Sum(record => (long)Encoding.UTF8.GetByteCount(record) + 1L),
            bytes.LongLength);
    }

    [Fact]
    public async Task Generate_WithExactPairBoundary_WritesOnlyCompletePairs()
    {
        using TemporaryWorkspace workspace = new();
        string referencePath = workspace.FilePath("reference.txt");
        string exactPath = workspace.FilePath("exact.txt");
        string reducedPath = workspace.FilePath("reduced.txt");
        const int referenceSize = 4096;
        const int seed = 987;

        ConsoleResult reference = await ConsoleProcess.RunGeneratorAsync(
            "--output", referencePath,
            "--size", referenceSize.ToString(CultureInfo.InvariantCulture),
            "--seed", seed.ToString(CultureInfo.InvariantCulture));
        byte[] referenceBytes = File.ReadAllBytes(referencePath);
        ConsoleResult exact = await ConsoleProcess.RunGeneratorAsync(
            "--output", exactPath,
            "--size", referenceBytes.Length.ToString(CultureInfo.InvariantCulture),
            "--seed", seed.ToString(CultureInfo.InvariantCulture));
        ConsoleResult reduced = await ConsoleProcess.RunGeneratorAsync(
            "--output", reducedPath,
            "--size", (referenceBytes.Length - 1).ToString(CultureInfo.InvariantCulture),
            "--seed", seed.ToString(CultureInfo.InvariantCulture));

        Assert.True(reference.ExitCode == 0, reference.StandardError);
        Assert.True(exact.ExitCode == 0, exact.StandardError);
        Assert.True(reduced.ExitCode == 0, reduced.StandardError);
        string[] referenceRecords = OutputAssertions.ReadRecords(referencePath);
        Assert.True(referenceRecords.Length >= 4);
        Assert.Contains(referenceRecords, record => record.Any(character => character > 0x7F));
        Assert.Equal(referenceBytes, File.ReadAllBytes(exactPath));
        Assert.Equal(referenceRecords[..^2], OutputAssertions.ReadRecords(reducedPath));
        int finalPairBytes = Encoding.UTF8.GetByteCount(referenceRecords[^2]) + 1 +
            Encoding.UTF8.GetByteCount(referenceRecords[^1]) + 1;
        Assert.Equal(referenceBytes.Length - finalPairBytes, File.ReadAllBytes(reducedPath).Length);
    }

    [Fact]
    public async Task Generate_WithReportedAutomaticSeed_ReproducesOutput()
    {
        using TemporaryWorkspace workspace = new();
        string automaticPath = workspace.FilePath("automatic.txt");
        string reproducedPath = workspace.FilePath("reproduced.txt");

        ConsoleResult automatic = await ConsoleProcess.RunGeneratorAsync(
            "--output", automaticPath,
            "--size", "2048");
        Match seedMatch = Regex.Match(automatic.StandardOutput, @"^Seed: (-?\d+)\r?\n$");
        ConsoleResult reproduced = await ConsoleProcess.RunGeneratorAsync(
            "--output", reproducedPath,
            "--size", "2048",
            "--seed", seedMatch.Groups[1].Value);

        Assert.True(automatic.ExitCode == 0, automatic.StandardError);
        Assert.True(seedMatch.Success, $"No reproducible seed was reported: {automatic.StandardOutput}");
        Assert.True(reproduced.ExitCode == 0, reproduced.StandardError);
        Assert.NotEmpty(File.ReadAllBytes(automaticPath));
        Assert.Equal(File.ReadAllBytes(automaticPath), File.ReadAllBytes(reproducedPath));
    }

    [Fact]
    public async Task Generate_WithTinyTarget_LeavesNoFiles()
    {
        using TemporaryWorkspace workspace = new();
        string outputPath = workspace.FilePath("records.txt");

        ConsoleResult result = await ConsoleProcess.RunGeneratorAsync(
            "--output", outputPath,
            "--size", "1",
            "--seed", "42");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("pair", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.StandardOutput);
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Path));
    }

    [Theory]
    [MemberData(nameof(InvalidArguments))]
    public async Task Generate_WithInvalidArguments_RejectsRequest(string[] arguments, string expectedDiagnostic)
    {
        using TemporaryWorkspace workspace = new();
        string outputPath = workspace.FilePath("records.txt");
        string[] resolvedArguments = arguments
            .Select(argument => argument == "{output}" ? outputPath : argument)
            .ToArray();

        ConsoleResult result = await ConsoleProcess.RunGeneratorAsync(resolvedArguments);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(expectedDiagnostic, result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.StandardOutput);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Path));
    }

    [Theory]
    [MemberData(nameof(UnsafePaths))]
    public async Task Generate_WithUnsafePath_PreservesExistingData(string scenario, string expectedDiagnostic)
    {
        using TemporaryWorkspace workspace = new();
        string outputPath = scenario == "missing-parent"
            ? Path.Combine(workspace.DirectoryPath("missing"), "records.txt")
            : workspace.FilePath("records.txt");
        byte[] existingBytes = Encoding.UTF8.GetBytes("keep this data\n");
        if (scenario == "existing-file")
        {
            File.WriteAllBytes(outputPath, existingBytes);
        }
        else if (scenario == "existing-directory")
        {
            Directory.CreateDirectory(outputPath);
        }

        ConsoleResult result = await ConsoleProcess.RunGeneratorAsync(
            "--output", outputPath,
            "--size", "512",
            "--seed", "42");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(expectedDiagnostic, result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.StandardOutput);
        if (scenario == "existing-file")
        {
            Assert.Equal(existingBytes, File.ReadAllBytes(outputPath));
        }
        else if (scenario == "existing-directory")
        {
            Assert.True(Directory.Exists(outputPath));
        }
        else
        {
            Assert.False(Directory.Exists(workspace.DirectoryPath("missing")));
        }

        Assert.Empty(Directory.GetFiles(workspace.Path, "*.tmp", SearchOption.AllDirectories));
    }

    private static (long Number, string Text) ParseCanonicalRecord(string record)
    {
        int delimiter = record.IndexOf(". ", StringComparison.Ordinal);
        Assert.True(delimiter > 0, $"Record is not in canonical form: {record}");
        string numberPart = record[..delimiter];
        long number = long.Parse(numberPart, NumberStyles.None, CultureInfo.InvariantCulture);
        Assert.Equal(number.ToString(CultureInfo.InvariantCulture), numberPart);
        string text = record[(delimiter + 2)..];
        Assert.NotEmpty(text);
        Assert.DoesNotContain('\r', record);
        return (number, text);
    }
}
