namespace LargeFileSorting.Application.Generation;

public sealed record GeneratorOptions(string OutputPath, long SizeBytes, int Seed);
