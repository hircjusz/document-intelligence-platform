using System.Globalization;
using System.Text;

namespace DocumentIntelligence.Application.Search;

/// <summary>
/// Splits text into words and folds them the way the full-text catalog compares them:
/// case-insensitive and accent-insensitive, with "ł" folded to "l" (SRCH-3, ADR 0003).
/// </summary>
public static class TextFolding
{
    /// <summary>A word in a text: its start offset, length and folded form.</summary>
    public readonly record struct Word(int Start, int Length, string Folded)
    {
        public int End => Start + Length;
    }

    /// <summary>Words are runs of letters and digits; everything else separates them.</summary>
    public static List<Word> Words(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var words = new List<Word>();
        var index = 0;
        while (index < text.Length)
        {
            if (!IsWordChar(text[index]))
            {
                index++;
                continue;
            }

            var start = index;
            while (index < text.Length && IsWordChar(text[index]))
            {
                index++;
            }

            words.Add(new Word(start, index - start, Fold(text.AsSpan(start, index - start))));
        }

        return words;
    }

    /// <summary>Lower-cases and removes diacritics; "ł" has no Unicode decomposition, so it is mapped explicitly.</summary>
    public static string Fold(ReadOnlySpan<char> word)
    {
        var decomposed = word.ToString().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(character == 'ł' ? 'l' : character);
        }

        return builder.ToString();
    }

    // Combining marks count as part of a word so decomposed input (e.g. "z" + U+0307) stays one word.
    private static bool IsWordChar(char character) =>
        char.IsLetterOrDigit(character)
        || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark;
}
