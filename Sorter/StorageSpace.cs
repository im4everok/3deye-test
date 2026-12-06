using System.Globalization;

namespace Sorter;

internal static class StorageSpace
{
    private const long MaximumLengthPrefixBytes = 5;
    private const long RecordSerializationOverheadBytes = 9 + 2 * MaximumLengthPrefixBytes;

    public static void Validate(string inputPath, string outputPath, string temporaryDirectory)
    {
        long inputBytes = new FileInfo(inputPath).Length;
        long outputBytes = SaturatingAdd(inputBytes, 1);
        long temporaryBytes = EstimateMaximumTemporaryBytes(inputBytes);
        DriveInfo outputDrive = GetDrive(outputPath);
        DriveInfo temporaryDrive = GetDrive(temporaryDirectory);
        StringComparer driveComparer = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        if (driveComparer.Equals(outputDrive.Name, temporaryDrive.Name))
        {
            ValidateAvailableSpace(
                outputDrive,
                SaturatingAdd(outputBytes, temporaryBytes),
                "temporary Sorted Runs, intermediate merges, and the staged output");
            return;
        }

        ValidateAvailableSpace(
            temporaryDrive,
            temporaryBytes,
            "temporary Sorted Runs and intermediate merges");
        ValidateAvailableSpace(outputDrive, outputBytes, "the staged output");
    }

    private static long EstimateMaximumTemporaryBytes(long inputBytes)
    {
        if (inputBytes == 0)
        {
            return 0;
        }

        long maximumRecords = SaturatingAdd(inputBytes / 4, 1);
        long serializedRunBytes = SaturatingAdd(
            SaturatingMultiply(inputBytes, 2),
            SaturatingMultiply(maximumRecords, RecordSerializationOverheadBytes));
        return SaturatingMultiply(serializedRunBytes, 2);
    }

    private static DriveInfo GetDrive(string path)
    {
        string fullPath = Path.GetFullPath(path);
        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        DriveInfo? selectedDrive = null;
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || !ContainsPath(drive.Name, fullPath, comparison))
            {
                continue;
            }

            if (selectedDrive is null || drive.Name.Length > selectedDrive.Name.Length)
            {
                selectedDrive = drive;
            }
        }

        if (selectedDrive is not null)
        {
            return selectedDrive;
        }

        string root = Path.GetPathRoot(fullPath) ??
            throw new IOException($"The storage drive for '{fullPath}' could not be determined.");
        return new DriveInfo(root);
    }

    private static bool ContainsPath(string root, string path, StringComparison comparison)
    {
        string rootWithoutSeparator = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (path.Equals(rootWithoutSeparator, comparison))
        {
            return true;
        }

        string rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar) ||
            root.EndsWith(Path.AltDirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        return path.StartsWith(rootWithSeparator, comparison);
    }

    private static void ValidateAvailableSpace(DriveInfo drive, long requiredBytes, string purpose)
    {
        long availableBytes = drive.AvailableFreeSpace;
        if (requiredBytes <= availableBytes)
        {
            return;
        }

        throw new IOException(
            $"Likely insufficient free space on drive '{drive.Name}'. A conservative estimate requires " +
            $"{requiredBytes.ToString("N0", CultureInfo.InvariantCulture)} bytes for {purpose}, but only " +
            $"{availableBytes.ToString("N0", CultureInfo.InvariantCulture)} bytes are available. Free additional " +
            "space or select a different output directory or --temp-directory. Disk-full errors can still occur later.");
    }

    private static long SaturatingAdd(long left, long right)
    {
        return left > long.MaxValue - right ? long.MaxValue : left + right;
    }

    private static long SaturatingMultiply(long value, long multiplier)
    {
        return value > long.MaxValue / multiplier ? long.MaxValue : value * multiplier;
    }
}
