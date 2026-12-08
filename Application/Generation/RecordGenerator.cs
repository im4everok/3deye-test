using System.Globalization;
using System.Text;
using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Generation;

public static class RecordGenerator
{
    private const int PhrasePoolSize = 32;
    private static readonly UTF8Encoding Utf8 = new(false);
    private static readonly string[] Words =
    [
        "apple", "banana", "cherry", "apricot", "plum", "melon", "orange", "peach",
        "river", "stone", "cloud", "forest", "meadow", "island", "harbor", "garden",
        "café", "naïve", "東京", "🍎", "Äpfel", "åpple", "привіт", "ελληνικά"
    ];

    public static void Generate(GeneratorOptions options, IGenerationOutput output)
    {
        Random random = new(options.Seed);
        string[] phrases = CreatePhrasePool(random);
        long bytesWritten = 0;
        while (true)
        {
            string text = phrases[random.Next(phrases.Length)];
            Record first = CreateRecord(random.NextInt64(long.MaxValue), text);
            Record second = CreateRecord(random.NextInt64(long.MaxValue), text);
            long pairBytes = Utf8.GetByteCount(first.OriginalContent) + 1L +
                Utf8.GetByteCount(second.OriginalContent) + 1L;
            if (pairBytes > options.SizeBytes - bytesWritten)
            {
                break;
            }

            output.Write(first);
            output.Write(second);
            bytesWritten += pairBytes;
        }

        if (bytesWritten == 0)
        {
            throw new InvalidDataException("The size is too small for one complete duplicate-text pair.");
        }

        output.Publish();
    }

    private static string[] CreatePhrasePool(Random random)
    {
        string[] phrases = new string[PhrasePoolSize];
        for (int index = 0; index < phrases.Length; index++)
        {
            phrases[index] = $"{Words[random.Next(Words.Length)]} {Words[random.Next(Words.Length)]}";
        }

        return phrases;
    }

    private static Record CreateRecord(long number, string text)
    {
        string content = string.Create(CultureInfo.InvariantCulture, $"{number}. {text}");
        return new Record(number, text, content);
    }
}
