using System.Text;

namespace DocumentIntelligence.Application.Search;

/// <summary>
/// A short excerpt of page text around the first match, with whitespace collapsed and the matches
/// inside it as offsets relative to <see cref="Text"/> (SRCH-2). The flags say whether text was
/// cut at the start or end, so a client can show an ellipsis.
/// </summary>
public sealed record Snippet(string Text, IReadOnlyList<TextSpan> Highlights, bool TruncatedStart, bool TruncatedEnd)
{
    public const int ContextBefore = 60;
    public const int ContextAfter = 120;
    public const int PassageLength = 300;

    public static Snippet Create(string text, IReadOnlyList<TextSpan> matches)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(matches);

        var anchor = matches.Count > 0 ? matches[0] : new TextSpan(0, 0);
        var start = WordStartAtOrBefore(text, Math.Max(0, anchor.Start - ContextBefore));
        var end = WordEndAtOrAfter(text, Math.Min(text.Length, anchor.Start + anchor.Length + ContextAfter));
        return Cut(text, start, end, matches);
    }

    /// <summary>The beginning of a passage found by meaning, which has no matching words to centre on.</summary>
    public static Snippet OfPassage(string text, TextChunk passage)
    {
        ArgumentNullException.ThrowIfNull(text);

        var end = Math.Min(passage.End, WordEndAtOrAfter(text, Math.Min(passage.End, passage.Start + PassageLength)));
        return Cut(text, passage.Start, end, []);
    }

    private static Snippet Cut(string text, int start, int end, IReadOnlyList<TextSpan> matches)
    {
        // Copy text[start..end) collapsing whitespace runs, and remember where each source index lands.
        var builder = new StringBuilder(end - start);
        var map = new int[end - start + 1];
        var previousWasSpace = true;
        for (var index = start; index < end; index++)
        {
            map[index - start] = builder.Length;
            if (char.IsWhiteSpace(text[index]))
            {
                if (!previousWasSpace)
                {
                    builder.Append(' ');
                }

                previousWasSpace = true;
            }
            else
            {
                builder.Append(text[index]);
                previousWasSpace = false;
            }
        }

        map[end - start] = builder.Length;
        var trimmedLength = builder.ToString().TrimEnd().Length;
        var highlights = matches
            .Where(m => m.Start >= start && m.Start + m.Length <= end)
            .Select(m =>
            {
                var from = map[m.Start - start];
                var to = Math.Min(map[m.Start + m.Length - start], trimmedLength);
                return new TextSpan(from, to - from);
            })
            .ToList();

        return new Snippet(builder.ToString(0, trimmedLength), highlights, start > 0, end < text.Length);
    }

    // Snap to a word boundary so the snippet does not start or end mid-word, but never move far
    // (a long run without spaces, such as a URL, keeps the hard cut).
    private const int MaxBoundaryShift = 20;

    private static int WordStartAtOrBefore(string text, int index)
    {
        var limit = Math.Max(0, index - MaxBoundaryShift);
        var candidate = index;
        while (candidate > limit && !char.IsWhiteSpace(text[candidate - 1]))
        {
            candidate--;
        }

        return candidate == 0 || char.IsWhiteSpace(text[candidate - 1]) ? candidate : index;
    }

    private static int WordEndAtOrAfter(string text, int index)
    {
        var limit = Math.Min(text.Length, index + MaxBoundaryShift);
        var candidate = index;
        while (candidate < limit && !char.IsWhiteSpace(text[candidate]))
        {
            candidate++;
        }

        return candidate == text.Length || char.IsWhiteSpace(text[candidate]) ? candidate : index;
    }
}
