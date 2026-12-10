using LargeFileSorting.Sorting;

try
{
    SorterOptions options = SorterOptions.Parse(args);
    ExternalSorter sorter = new(options);
    sorter.Sort();
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Error: {exception.Message}");
    return 1;
}
