using System.Globalization;
using System.Text;

namespace LargeFileSorting.Generation;

public sealed class RecordGenerator
{
    private const int PhrasePoolSize = 1024;
    private const int MaximumWordsPerPhrase = 3;
    private const int LineFeedBytes = 1;

    private static readonly string[] Words =
    [
        "apple", "banana", "cherry", "apricot", "plum", "melon", "orange", "peach",
        "river", "stone", "cloud", "forest", "meadow", "island", "harbor", "garden",
        "Apple", "Banana", "Something", "Cherry", "yellow", "is", "the", "best",
        "café", "naïve", "東京", "🍎", "Äpfel", "åpple", "привіт", "ελληνικά"
    ];

    private readonly int _seed;

    public RecordGenerator(int seed)
    {
        _seed = seed;
    }

    public IEnumerable<string> GenerateLines(long maximumBytes)
    {
        Random random = new(_seed);
        string[] phrases = CreatePhrasePool(random);
        long remainingBytes = maximumBytes;
        bool generatedAnyPair = false;
        while (true)
        {
            string text = phrases[random.Next(phrases.Length)];
            string first = FormatLine(random.NextInt64(long.MaxValue), text);
            string second = FormatLine(random.NextInt64(long.MaxValue), text);
            long pairBytes = LineBytes(first) + LineBytes(second);
            if (pairBytes > remainingBytes)
            {
                break;
            }

            remainingBytes -= pairBytes;
            generatedAnyPair = true;
            yield return first;
            yield return second;
        }

        if (!generatedAnyPair)
        {
            throw new InvalidDataException("The size is too small for one complete duplicate-text pair.");
        }
    }

    private static string[] CreatePhrasePool(Random random)
    {
        string[] phrases = new string[PhrasePoolSize];
        for (int index = 0; index < phrases.Length; index++)
        {
            int wordCount = random.Next(1, MaximumWordsPerPhrase + 1);
            phrases[index] = string.Join(' ', Enumerable.Range(0, wordCount).Select(_ => Words[random.Next(Words.Length)]));
        }

        return phrases;
    }

    private static string FormatLine(long number, string text)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{number}. {text}");
    }

    private static long LineBytes(string line)
    {
        return Encoding.UTF8.GetByteCount(line) + LineFeedBytes;
    }
}
