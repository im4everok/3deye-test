namespace LargeFileSorting.Application.Records;

internal static class RecordMemory
{
    private const long RecordOverheadBytes = 128;
    private const long Utf16CodeUnitSizeBytes = 2;
    private const long MaximumEstimatedMemoryPerUtf8Byte = 4;

    public static long EstimateBytes(Record record)
    {
        return RecordOverheadBytes + Utf16CodeUnitSizeBytes *
            ((long)record.OriginalContent.Length + record.Text.Length);
    }

    public static long GetMaximumUtf8Bytes(long maximumEstimatedBytes)
    {
        long availableBytes = maximumEstimatedBytes - RecordOverheadBytes;
        return availableBytes > 0 ? availableBytes / MaximumEstimatedMemoryPerUtf8Byte : 0;
    }
}
