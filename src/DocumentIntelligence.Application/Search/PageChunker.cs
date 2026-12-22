namespace DocumentIntelligence.Application.Search;

/// <summary>A piece of a page's text, as offsets into that text.</summary>
public readonly record struct TextChunk(int Start, int Length)
{
    public int End => Start + Length;
}

/// <summary>
/// Splits a page into chunks small enough to have one meaning. A chunk ends at a paragraph, else a
/// sentence or line, else a word; neighbours overlap so a thought cut at the border stays findable.
/// </summary>
public static class PageChunker
{
    public const int MaxLength = 1500;
    public const int Overlap = 150;

    public static IReadOnlyList<TextChunk> Split(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var chunks = new List<TextChunk>();
        var end = text.TrimEnd().Length;
        var start = SkipWhiteSpace(text, 0, end);
        while (start < end)
        {
            var cut = end - start <= MaxLength ? end : FindCut(text, start);
            chunks.Add(new TextChunk(start, text.AsSpan(start, cut - start).TrimEnd().Length));
            if (cut == end)
            {
                break;
            }

            start = SkipWhiteSpace(text, OverlapStart(text, cut), end);
        }

        return chunks;
    }

    // Looks only in the second half, so chunks stay large and the next one always starts further on.
    private static int FindCut(string text, int start)
    {
        var limit = start + MaxLength;
        var earliest = start + (MaxLength / 2);
        var sentence = 0;
        var word = 0;
        for (var i = limit; i > earliest; i--)
        {
            if (!char.IsWhiteSpace(text[i]))
            {
                continue;
            }

            if (IsParagraphEnd(text, i))
            {
                return i;
            }

            if (sentence == 0 && (text[i] == '\n' || text[i - 1] is '.' or '!' or '?'))
            {
                sentence = i;
            }

            word = word == 0 ? i : word;
        }

        if (sentence > 0 || word > 0)
        {
            return sentence > 0 ? sentence : word;
        }

        return char.IsLowSurrogate(text[limit]) ? limit - 1 : limit;
    }

    private static bool IsParagraphEnd(string text, int index)
    {
        if (text[index] != '\n')
        {
            return false;
        }

        var previous = index - 1;
        while (previous >= 0 && text[previous] is (' ' or '\t' or '\r'))
        {
            previous--;
        }

        return previous >= 0 && text[previous] == '\n';
    }

    // The first word start in the overlap; no overlap when it has no word break.
    private static int OverlapStart(string text, int cut)
    {
        for (var i = cut - Overlap; i < cut; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                return i;
            }
        }

        return cut;
    }

    private static int SkipWhiteSpace(string text, int index, int end)
    {
        while (index < end && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index;
    }
}
