using LargeFileSorting.Files;
using LargeFileSorting.Generation;

try
{
    GeneratorOptions options = GeneratorOptions.Parse(args);
    RecordGenerator generator = new(options.Seed);

    using StagedOutputFile output = new(options.OutputPath);
    foreach (string line in generator.GenerateLines(options.SizeBytes))
    {
        output.WriteLine(line);
    }

    output.Publish();
    Console.WriteLine($"Seed: {options.Seed}");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Error: {exception.Message}");
    return 1;
}
