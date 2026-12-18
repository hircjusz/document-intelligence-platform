using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Application.Classification;

/// <summary>
/// Stage 1 automatic categorisation (PRC-8): the category whose keywords best match the text wins.
/// <para>
/// Matching works on words, case- and accent-insensitively like search (<see cref="TextFolding"/>), and
/// tolerates Polish inflection without a dictionary: a keyword word of five or more letters drops a
/// final vowel ("umowa" → "umow"), and a text word matches when it starts with the result and has at
/// most <see cref="MaxExtraLetters"/> letters more ("umowy", "umowie", "fakturze", "sądu"). Words shorter
/// than three letters must match exactly. A keyword of several words ("termin płatności") matches the
/// same words in a row on one page.
/// </para>
/// <para>
/// Ranking: more different keywords matched wins, then more occurrences. A full tie between the best
/// two, or no match at all, gives "Other" with confidence 0: the scorer does not guess. Confidence is
/// strength × dominance, where strength = 1 − 0.5^(keywords matched) (one keyword 0.5, two 0.75, three
/// 0.875) and dominance = the winner's share of all keyword occurrences found across categories.
/// </para>
/// </summary>
public static class KeywordScorer
{
    /// <summary>How many letters a text word may have beyond a keyword word's stem.</summary>
    public const int MaxExtraLetters = 4;

    private const int MinPrefixLength = 3;
    private const int MinStemmedLength = 5;

    /// <summary>Picks the best category for the text, or "Other" when none or several fit equally.</summary>
    public static ClassificationResult Classify(IReadOnlyList<string> pageTexts, IEnumerable<CategoryKeywords> categories)
    {
        var candidates = Score(pageTexts, categories)
            .Where(s => s.MatchedKeywords > 0)
            .OrderByDescending(s => s.MatchedKeywords)
            .ThenByDescending(s => s.Occurrences)
            .ToList();

        if (candidates.Count == 0)
        {
            return ClassificationResult.Other;
        }

        var best = candidates[0];
        if (candidates.Count > 1
            && candidates[1].MatchedKeywords == best.MatchedKeywords
            && candidates[1].Occurrences == best.Occurrences)
        {
            return ClassificationResult.Other;
        }

        var strength = 1 - Math.Pow(0.5, best.MatchedKeywords);
        var dominance = best.Occurrences / (double)candidates.Sum(s => s.Occurrences);
        return new ClassificationResult(best.CategoryId, Math.Round(strength * dominance, 2));
    }

    /// <summary>Scores every category against the text, in the order given.</summary>
    public static IReadOnlyList<CategoryScore> Score(IReadOnlyList<string> pageTexts, IEnumerable<CategoryKeywords> categories)
    {
        ArgumentNullException.ThrowIfNull(pageTexts);
        ArgumentNullException.ThrowIfNull(categories);

        var pages = pageTexts.Select(text => TextFolding.Words(text ?? string.Empty)).ToList();
        var scores = new List<CategoryScore>();
        foreach (var category in categories)
        {
            var matched = 0;
            var occurrences = 0;
            foreach (var keyword in category.Keywords)
            {
                var pattern = Pattern(keyword);
                if (pattern.Length == 0)
                {
                    continue;
                }

                var count = pages.Sum(words => CountOccurrences(words, pattern));
                if (count > 0)
                {
                    matched++;
                    occurrences += count;
                }
            }

            scores.Add(new CategoryScore(category.CategoryId, matched, occurrences));
        }

        return scores;
    }

    private static string[] Pattern(string keyword) =>
        [.. TextFolding.Words(keyword ?? string.Empty).Select(w => Stem(w.Folded))];

    private static string Stem(string folded) =>
        folded.Length >= MinStemmedLength && "aeiouy".Contains(folded[^1], StringComparison.Ordinal)
            ? folded[..^1]
            : folded;

    private static int CountOccurrences(List<TextFolding.Word> words, string[] pattern)
    {
        var count = 0;
        var start = 0;
        while (start + pattern.Length <= words.Count)
        {
            if (MatchesAt(words, start, pattern))
            {
                count++;
                start += pattern.Length;
            }
            else
            {
                start++;
            }
        }

        return count;
    }

    private static bool MatchesAt(List<TextFolding.Word> words, int start, string[] pattern)
    {
        for (var offset = 0; offset < pattern.Length; offset++)
        {
            if (!WordMatches(words[start + offset].Folded, pattern[offset]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool WordMatches(string word, string stem) =>
        stem.Length < MinPrefixLength
            ? string.Equals(word, stem, StringComparison.Ordinal)
            : word.StartsWith(stem, StringComparison.Ordinal) && word.Length - stem.Length <= MaxExtraLetters;
}
