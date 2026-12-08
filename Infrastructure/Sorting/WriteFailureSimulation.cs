namespace LargeFileSorting.Infrastructure.Sorting;

internal static class WriteFailureSimulation
{
    private const string EnabledValue = "1";

    public static void OnSortedRunRecord()
    {
        ThrowIfRequested("SORTER_TEST_FAIL_RUN_WRITE", "Sorted Run");
    }

    public static void OnFinalOutputRecord()
    {
        ThrowIfRequested("SORTER_TEST_FAIL_FINAL_OUTPUT_WRITE", "final output");
    }

    private static void ThrowIfRequested(string environmentVariable, string operation)
    {
        if (Environment.GetEnvironmentVariable(environmentVariable) == EnabledValue)
        {
            throw new IOException($"Simulated {operation} write failure.");
        }
    }
}
