using LargeFileSorting.Application.Records;
using Record = LargeFileSorting.Application.Records.Record;

namespace Sorter.Tests;

public sealed class RecordComparerTests
{
    private readonly RecordComparer _comparer = RecordComparer.Instance;

    [Fact]
    public void Text_is_compared_before_number()
    {
        Record apple = new(100, "Apple", "100.Apple");
        Record banana = new(1, "Banana", "1. Banana");

        Assert.True(_comparer.Compare(apple, banana) < 0);
        Assert.True(_comparer.Compare(banana, apple) > 0);
    }

    [Fact]
    public void Equal_text_uses_ascending_numeric_order()
    {
        Record smaller = new(1, "Apple", "1. Apple");
        Record larger = new(415, "Apple", "415.Apple");

        Assert.True(_comparer.Compare(smaller, larger) < 0);
        Assert.True(_comparer.Compare(larger, smaller) > 0);
    }

    [Fact]
    public void Complete_equal_keys_compare_equal_even_when_delimiters_differ()
    {
        Record spaced = new(1, "Apple", "1. Apple");
        Record unspaced = new(1, "Apple", "1.Apple");

        Assert.Equal(0, _comparer.Compare(spaced, unspaced));
    }

    [Theory]
    [InlineData("Apple", "apple")]
    [InlineData("A", "A ")]
    [InlineData("A B", "A.B")]
    [InlineData("Äpple", "åpple")]
    [InlineData("åpple", "🍎")]
    public void Text_comparison_is_ordinal_and_uses_the_complete_string(string smallerText, string largerText)
    {
        Record smaller = new(0, smallerText, $"0.{smallerText}");
        Record larger = new(0, largerText, $"0.{largerText}");

        Assert.True(_comparer.Compare(smaller, larger) < 0);
        Assert.True(_comparer.Compare(larger, smaller) > 0);
    }

    [Fact]
    public void Same_instance_compares_equal()
    {
        Record record = new(1, "Apple", "1. Apple");

        Assert.Equal(0, _comparer.Compare(record, record));
    }

    [Fact]
    public void Null_records_compare_equal()
    {
        Assert.Equal(0, _comparer.Compare(null, null));
    }

    [Fact]
    public void Null_sorts_before_non_null()
    {
        Record record = new(1, "Apple", "1. Apple");

        Assert.True(_comparer.Compare(null, record) < 0);
        Assert.True(_comparer.Compare(record, null) > 0);
    }
}
