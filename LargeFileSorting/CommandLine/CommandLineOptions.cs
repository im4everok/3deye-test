namespace LargeFileSorting.CommandLine;

public sealed class CommandLineOptions
{
    private readonly Dictionary<string, string> _values;

    private CommandLineOptions(Dictionary<string, string> values)
    {
        _values = values;
    }

    public static CommandLineOptions Parse(string[] arguments, string usage, params string[] allowedOptions)
    {
        if (arguments.Length == 0 || arguments.Length % 2 != 0)
        {
            throw new ArgumentException(usage);
        }

        HashSet<string> allowed = new(allowedOptions, StringComparer.Ordinal);
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        for (int index = 0; index < arguments.Length; index += 2)
        {
            string option = arguments[index];
            if (!allowed.Contains(option))
            {
                throw new ArgumentException($"Unknown option '{option}'. {usage}");
            }

            if (!values.TryAdd(option, arguments[index + 1]))
            {
                throw new ArgumentException($"Option '{option}' was provided more than once.");
            }
        }

        return new CommandLineOptions(values);
    }

    public string GetRequired(string option)
    {
        return _values.TryGetValue(option, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"Option '{option}' is required.");
    }

    public string? GetOptional(string option)
    {
        return _values.GetValueOrDefault(option);
    }
}
