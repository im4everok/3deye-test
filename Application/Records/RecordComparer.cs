namespace LargeFileSorting.Application.Records;

public sealed class RecordComparer : IComparer<Record>
{
    public static RecordComparer Instance { get; } = new();

    public int Compare(Record? left, Record? right)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }

        if (left is null)
        {
            return -1;
        }

        if (right is null)
        {
            return 1;
        }

        int textComparison = StringComparer.Ordinal.Compare(left.Text, right.Text);
        return textComparison != 0 ? textComparison : left.Number.CompareTo(right.Number);
    }
}
