using System.Text;

namespace Sorter.Tests;

public sealed class SorterConsoleTests
{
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

    [Fact]
    public async Task Assignment_example_is_sorted_and_all_records_are_preserved()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        string[] input =
        [
            "415.Apple",
            "30432. Something something something",
            "1. Apple",
            "32. Cherry isthebest",
            "2. Banana is yellow"
        ];
        File.WriteAllText(inputPath, string.Join('\n', input) + '\n', new UTF8Encoding(false));

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal(
            [
                "1. Apple",
                "415.Apple",
                "2. Banana is yellow",
                "32. Cherry isthebest",
                "30432. Something something something"
            ],
            SortedOutput.ReadRecords(outputPath));
        SortedOutput.AssertOrderingAndMultiset(input, outputPath);
    }

    [Fact]
    public async Task Complex_records_use_ordinal_composite_order_and_preserve_original_content()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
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
        File.WriteAllText(inputPath, string.Join('\n', input) + '\n', new UTF8Encoding(false));

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(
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
            ],
            SortedOutput.ReadRecords(outputPath));
        SortedOutput.AssertOrderingAndMultiset(input, outputPath);
    }

    [Fact]
    public async Task Bom_crlf_and_unterminated_final_record_are_normalized_without_rewriting_records()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes =
        [
            0xEF, 0xBB, 0xBF,
            ..Encoding.UTF8.GetBytes("2. second\r\n1.first\r\n3. third")
        ];
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(
            ["1.first", "2. second", "3. third"],
            SortedOutput.ReadRecords(outputPath));
        Assert.Equal(Encoding.UTF8.GetBytes("1.first\n2. second\n3. third\n"), File.ReadAllBytes(outputPath));
        SortedOutput.AssertOrderingAndMultiset(["1.first", "2. second", "3. third"], outputPath);
    }

    [Fact]
    public async Task Empty_input_creates_an_empty_output()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        File.WriteAllBytes(inputPath, []);

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Empty(File.ReadAllBytes(outputPath));
        SortedOutput.AssertOrderingAndMultiset([], outputPath);
    }

    [Fact]
    public async Task Bom_only_input_creates_an_empty_output()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        File.WriteAllBytes(inputPath, [0xEF, 0xBB, 0xBF]);

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Empty(File.ReadAllBytes(outputPath));
        SortedOutput.AssertOrderingAndMultiset([], outputPath);
    }

    [Fact]
    public async Task Single_unterminated_record_keeps_its_delimiter_and_gains_lf()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        File.WriteAllText(inputPath, "415.Apple", new UTF8Encoding(false));

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(Encoding.UTF8.GetBytes("415.Apple\n"), File.ReadAllBytes(outputPath));
        SortedOutput.AssertOrderingAndMultiset(["415.Apple"], outputPath);
    }

    [Fact]
    public async Task Invalid_utf8_reports_its_actual_line_and_preserves_input_without_output()
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes =
        [
            ..Encoding.UTF8.GetBytes("1. first\n2. second\n3. "),
            0xFF,
            ..Encoding.UTF8.GetBytes("\n4. fourth\n")
        ];
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 3", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("UTF-8", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
    }

    [Theory]
    [MemberData(nameof(MalformedRecords))]
    public async Task Malformed_record_reports_its_line_and_preserves_input_without_output(
        string malformedRecord,
        string expectedReason)
    {
        using var directory = new TemporaryDirectory();
        string inputPath = Path.Combine(directory.Path, "input.txt");
        string outputPath = Path.Combine(directory.Path, "output.txt");
        byte[] inputBytes = Encoding.UTF8.GetBytes($"7. valid\n{malformedRecord}\n9. valid\n");
        File.WriteAllBytes(inputPath, inputBytes);

        ConsoleResult result = await SorterConsole.RunAsync("--input", inputPath, "--output", outputPath);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("line 2", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expectedReason, result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(inputBytes, File.ReadAllBytes(inputPath));
        Assert.False(File.Exists(outputPath));
    }
}
