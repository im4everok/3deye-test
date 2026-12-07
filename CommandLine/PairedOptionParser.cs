namespace ConsoleApplications;

internal static class PairedOptionParser
{
    public static Dictionary<string, string> Parse(
        string[] arguments,
        string usage,
        params string[] allowedOptions)
    {
        if (arguments.Length == 0 || arguments.Length % 2 != 0)
        {
            throw new ArgumentException(usage);
        }

        HashSet<string> allowed = new(allowedOptions, StringComparer.Ordinal);
        Dictionary<string, string> options = new(StringComparer.Ordinal);
        for (int index = 0; index < arguments.Length; index += 2)
        {
            string option = arguments[index];
            if (!allowed.Contains(option))
            {
                throw new ArgumentException($"Unknown option '{option}'. {usage}");
            }

            if (!options.TryAdd(option, arguments[index + 1]))
            {
                throw new ArgumentException($"Option '{option}' was provided more than once.");
            }
        }

        return options;
    }
}
