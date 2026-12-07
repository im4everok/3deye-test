namespace Sorter;

internal static class RecordMemory
{
    private const long RecordOverheadBytes = 128;

    public static long EstimateBytes(Record record)
    {
        return RecordOverheadBytes + 2L * ((long)record.OriginalContent.Length + record.Text.Length);
    }

    public static long GetMaximumUtf8Bytes(long maximumEstimatedBytes)
    {
        long availableBytes = maximumEstimatedBytes - RecordOverheadBytes;
        return availableBytes > 0 ? availableBytes / 4 : 0;
    }
}
