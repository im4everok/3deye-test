using System.Text;

namespace LargeFileSorting.IntegrationTests;

/// <summary>
/// <list type="number">
/// <item><description>The assignment example is written in its literal expected order.</description></item>
/// <item><description>Complex records use ordinal text and numeric ordering while preserving content and duplicates.</description></item>
/// <item><description>Empty, BOM-only, CRLF, single-record, and unterminated inputs are accepted.</description></item>
/// <item><description>Malformed records report their input line and publish no output.</description></item>
/// <item><description>Invalid UTF-8 reports its input line and preserves the input.</description></item>
/// <item><description>Invalid options are rejected before processing.</description></item>
/// <item><description>Unsafe paths preserve existing data and create no partial work.</description></item>
/// </list>
/// </summary>
public sealed class SorterConsoleTests
{
    public static TheoryData<byte[], string> AcceptedInputs => new()
    {
        { Array.Empty<byte>(), string.Empty },
        { new byte[] { 0xEF, 0xBB, 0xBF }, string.Empty },
        { Encoding.UTF8.GetBytes("2. second\r\n1.first\r\n"), "1.first\n2. second\n" },
        { Encoding.UTF8.GetBytes("415.Apple\n"), "415.Apple\n" },
        { Encoding.UTF8.GetBytes("2. second\r\n1.first"), "1.first\n2. second\n" }
    };

    public static TheoryData<string, string> MalformedRecords => new()
    {
        { string.Empty, "blank" },
        { "Apple", "delimiter" },
        { "1.", "text" },
        { "1. ", "text" },
        { "1.  Apple", "space" },
        { "+1. Apple", "number" },
        { "-1. Apple", "number" },
        { "one. Apple", "number" },
        { "9223372036854775808. Apple", "long" }
    };

    public static TheoryData<string[], string> InvalidOptions => new()
    {
        { Array.Empty<string>(), "usage" },
        { new[] { "--input", "{input}" }, "required" },
        { new[] { "--output", "{output}" }, "required" },
        { new[] { "--input", "{input}", "--output" }, "usage" },
        { new[] { "--input", "{input}", "--output", "{output}", "--unknown", "1" }, "unknown" },
        { new[] { "--input", "{input}", "--input", "{input}", "--output", "{output}" }, "more than once" },
        { new[] { "--input", "{input}", "--output", "{output}", "--memory", "" }, "memory" },
        { new[] { "--input", "{input}", "--output", "{output}", "--memory", "0" }, "memory" },
        { new[] { "--input", "{input}", "--output", "{output}", "--memory", "-1" }, "memory" },
        { new[] { "--input", "{input}", "--output", "{output}", "--memory", "1.5" }, "memory" },
        { new[] { "--input", "{input}", "--output", "{output}", "--memory", "many" }, "memory" },
        { new[] { "--input", "{input}", "--output", "{output}", "--memory", "9223372036854775808" }, "memory" },
        { new[] { "--input", "{input}", "--output", "{output}", "--workers", "" }, "workers" },
        { new[] { "--input", "{input}", "--output", "{output}", "--workers", "0" }, "workers" },
        { new[] { "--input", "{input}", "--output", "{output}", "--workers", "-1" }, "workers" },
        { new[] { "--input", "{input}", "--output", "{output}", "--workers", "1.5" }, "workers" },
        { new[] { "--input", "{input}", "--output", "{output}", "--workers", "many" }, "workers" },
        { new[] { "--input", "{input}", "--output", "{output}", "--workers", "2147483648" }, "workers" },
        { new[] { "--input", "{input}", "--output", "{output}", "--max-files-per-merge", "" }, "maximum files per merge" },
        { new[] { "--input", "{input}", "--output", "{output}", "--max-files-per-merge", "0" }, "maximum files per merge" },
        { new[] { "--input", "{input}", "--output", "{output}", "--max-files-per-merge", "1" }, "maximum files per merge" },
        { new[] { "--input", "{input}", "--output", "{output}", "--max-files-per-merge", "2.5" }, "maximum files per merge" },
        { new[] { "--input", "{input}", "--output", "{output}", "--max-files-per-merge", "many" }, "maximum files per merge" },
        { new[] { "--input", "{input}", "--output", "{output}", "--max-files-per-merge", "2147483648" }, "maximum files per merge" }
    };

    public static TheoryData<string, string> UnsafePaths => new()
    {
        { "existing-output", "exists" },
        { "input-collision", "different" },
        { "missing-input", "input" },
        { "missing-output-directory", "directory" },
        { "missing-temp-directory", "temporary" }
    };

    [Fact]
    public async Task Sort_WithAssignmentExample_WritesLiteralOutput()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] input =
        [
            "415.Apple",
            "30432. Something something something",
            "1. Apple",
            "32. Cherry isthebest",
            "2. Banana is yellow"
        ];
        string[] expected =
        [
            "1. Apple",
            "415.Apple",
            "2. Banana is yellow",
            "32. Cherry isthebest",
            "30432. Something something something"
        ];
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input) + '\n');
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal(expected, OutputAssertions.ReadRecords(outputPath));
        Assert.Equal(Encoding.UTF8.GetBytes(string.Join('\n', expected) + '\n'), File.ReadAllBytes(outputPath));
        OutputAssertions.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
    }

    [Fact]
    public async Task Sort_WithComplexRecords_PreservesOrderAndContent()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        string[] input =
        [
            "2.apple",
            "5.A.B",
            "10.Apple",
            "6.A  B",
            "9223372036854775807. A",
            "4. åpple",
            "2.Apple",
            "7.A B",
            "0.A",
            "9. 🍎",
            "5. A ",
            "1. Apple",
            "2. A",
            "3. Äpple",
            "1.A",
            "2.Apple"
        ];
        string[] expected =
        [
            "0.A",
            "1.A",
            "2. A",
            "9223372036854775807. A",
            "5. A ",
            "6.A  B",
            "7.A B",
            "5.A.B",
            "1. Apple",
            "2.Apple",
            "2.Apple",
            "10.Apple",
            "2.apple",
            "3. Äpple",
            "4. åpple",
            "9. 🍎"
        ];
        byte[] inputBytes = Encoding.UTF8.GetBytes(string.Join('\n', input) + '\n');
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(expected, OutputAssertions.ReadRecords(outputPath));
        Assert.Equal(Encoding.UTF8.GetBytes(string.Join('\n', expected) + '\n'), File.ReadAllBytes(outputPath));
        OutputAssertions.AssertOrderingAndMultiset(input, outputPath);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
    }

    [Theory]
    [MemberData(nameof(AcceptedInputs))]
    public async Task Sort_WithAcceptedInputVariation_WritesExpectedBytes(byte[] inputBytes, string expectedOutput)
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal(Encoding.UTF8.GetBytes(expectedOutput), File.ReadAllBytes(outputPath));
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, ".sorter-*.tmp"));
    }

    [Theory]
    [MemberData(nameof(MalformedRecords))]
    public async Task Sort_WithMalformedRecord_ReportsLineAndPreservesInput(
        string malformedRecord,
        string expectedReason)
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes($"7. valid\n{malformedRecord}\n9. valid\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 2", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expectedReason, result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, ".sorter-*.tmp"));
    }

    [Fact]
    public async Task Sort_WithInvalidUtf8_ReportsLineAndPreservesInput()
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes =
        [
            ..Encoding.UTF8.GetBytes("1. first\n2. second\n3. "),
            0xFF,
            ..Encoding.UTF8.GetBytes("\n4. fourth\n")
        ];
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 3", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("UTF-8", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        Assert.Empty(Directory.GetFiles(workspace.Path, ".sorter-*.tmp"));
    }

    [Theory]
    [MemberData(nameof(InvalidOptions))]
    public async Task Sort_WithInvalidOptions_RejectsRequest(string[] arguments, string expectedDiagnostic)
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = workspace.FilePath("output.txt");
        string temporaryParent = workspace.DirectoryPath("temporary");
        Directory.CreateDirectory(temporaryParent);
        byte[] inputBytes = Encoding.UTF8.GetBytes("1. record\n");
        File.WriteAllBytes(inputPath, inputBytes);
        string[] resolvedArguments = arguments.Select(argument => argument switch
        {
            "{input}" => inputPath,
            "{output}" => outputPath,
            _ => argument
        }).ToArray();

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(resolvedArguments);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(expectedDiagnostic, result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.StandardOutput);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
    }

    [Theory]
    [MemberData(nameof(UnsafePaths))]
    public async Task Sort_WithUnsafePath_PreservesExistingData(string scenario, string expectedDiagnostic)
    {
        using TemporaryWorkspace workspace = new();
        string inputPath = workspace.FilePath("input.txt");
        string outputPath = scenario switch
        {
            "input-collision" => inputPath,
            "missing-output-directory" => Path.Combine(workspace.DirectoryPath("missing-output"), "output.txt"),
            _ => workspace.FilePath("output.txt")
        };
        string temporaryParent = scenario == "missing-temp-directory"
            ? workspace.DirectoryPath("missing-temp")
            : workspace.DirectoryPath("temporary");
        byte[] inputBytes = Encoding.UTF8.GetBytes("2. second\n1. first\n");
        byte[] existingOutputBytes = Encoding.UTF8.GetBytes("keep this output\n");
        if (scenario != "missing-input")
        {
            File.WriteAllBytes(inputPath, inputBytes);
        }

        if (scenario == "existing-output")
        {
            File.WriteAllBytes(outputPath, existingOutputBytes);
        }

        if (scenario != "missing-temp-directory")
        {
            Directory.CreateDirectory(temporaryParent);
        }

        ConsoleResult result = await ConsoleProcess.RunSorterAsync(
            "--input", inputPath,
            "--output", outputPath,
            "--temp-directory", temporaryParent);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(expectedDiagnostic, result.StandardError, StringComparison.OrdinalIgnoreCase);
        if (scenario == "missing-input")
        {
            Assert.False(File.Exists(inputPath));
        }
        else
        {
            Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        }

        if (scenario == "existing-output")
        {
            Assert.Equal(existingOutputBytes, File.ReadAllBytes(outputPath));
        }
        else if (scenario != "input-collision")
        {
            Assert.False(File.Exists(outputPath));
        }

        if (scenario == "missing-output-directory")
        {
            Assert.False(Directory.Exists(workspace.DirectoryPath("missing-output")));
        }

        if (scenario == "missing-temp-directory")
        {
            Assert.False(Directory.Exists(temporaryParent));
        }
        else
        {
            Assert.Empty(Directory.EnumerateFileSystemEntries(temporaryParent));
        }

        Assert.Empty(Directory.GetFiles(workspace.Path, ".sorter-*.tmp", SearchOption.AllDirectories));
    }
}
