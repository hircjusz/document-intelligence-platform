namespace DocumentIntelligence.Application.Search;

/// <summary>A match in a text: start offset and length in characters.</summary>
public readonly record struct TextSpan(int Start, int Length);

/// <summary>
/// Finds where the terms of a query occur in page text, with the same word-level, case- and
/// accent-insensitive comparison as the full-text index. SQL Server full-text decides which pages
/// match; this finds the offsets for match counts, snippets and highlighting (SRCH-2, DET-5).
/// </summary>
public static class TextMatcher
{
    /// <summary>All occurrences of all terms, ordered by position, without overlaps.</summary>
    public static IReadOnlyList<TextSpan> FindMatches(string text, SearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(query);

        var words = TextFolding.Words(text);
        var found = new List<TextSpan>();
        foreach (var term in query.Terms)
        {
            var folded = term.Select(w => TextFolding.Fold(w)).ToArray();
            for (var start = 0; start + folded.Length <= words.Count; start++)
            {
                if (MatchesAt(words, start, folded))
                {
                    var last = words[start + folded.Length - 1];
                    found.Add(new TextSpan(words[start].Start, last.End - words[start].Start));
                }
            }
        }

        found.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : b.Length.CompareTo(a.Length));
        var result = new List<TextSpan>(found.Count);
        var end = -1;
        foreach (var span in found)
        {
            if (span.Start >= end)
            {
                result.Add(span);
                end = span.Start + span.Length;
            }
        }

        return result;
    }

    private static bool MatchesAt(List<TextFolding.Word> words, int start, string[] folded)
    {
        for (var offset = 0; offset < folded.Length; offset++)
        {
            if (!string.Equals(words[start + offset].Folded, folded[offset], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
