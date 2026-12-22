using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class SnippetTests
{
    [Fact]
    public void Short_text_is_kept_whole_with_whitespace_collapsed_and_highlights_moved()
    {
        const string text = "  Termin\n\npłatności   upływa  ";
        var matches = TextMatcher.FindMatches(text, SearchQuery.Parse("\"termin platnosci\""));

        var snippet = Snippet.Create(text, matches);

        Assert.Equal("Termin płatności upływa", snippet.Text);
        var highlight = Assert.Single(snippet.Highlights);
        Assert.Equal("Termin płatności", snippet.Text.Substring(highlight.Start, highlight.Length));
        Assert.False(snippet.TruncatedStart);
        Assert.False(snippet.TruncatedEnd);
    }

    [Fact]
    public void Long_text_is_cut_around_the_first_match_at_word_boundaries()
    {
        var before = string.Join(' ', Enumerable.Repeat("przed", 40));
        var after = string.Join(' ', Enumerable.Repeat("po", 100));
        var text = $"{before} faktura {after}";
        var matches = TextMatcher.FindMatches(text, SearchQuery.Parse("faktura"));

        var snippet = Snippet.Create(text, matches);

        Assert.True(snippet.TruncatedStart);
        Assert.True(snippet.TruncatedEnd);
        Assert.StartsWith("przed", snippet.Text, StringComparison.Ordinal);
        Assert.EndsWith("po", snippet.Text, StringComparison.Ordinal);
        Assert.True(snippet.Text.Length <= Snippet.ContextBefore + Snippet.ContextAfter + "faktura".Length + 2);
        var highlight = Assert.Single(snippet.Highlights);
        Assert.Equal("faktura", snippet.Text.Substring(highlight.Start, highlight.Length));
    }

    [Fact]
    public void Without_matches_the_snippet_starts_at_the_beginning()
    {
        var snippet = Snippet.Create("Pierwsza strona dokumentu.", []);

        Assert.Equal("Pierwsza strona dokumentu.", snippet.Text);
        Assert.Empty(snippet.Highlights);
    }

    [Fact]
    public void A_short_passage_is_shown_whole_without_the_text_around_it()
    {
        var snippet = Snippet.OfPassage("Wstęp. Najemca płaci\nczynsz. Koniec.", new TextChunk(7, 21));

        Assert.Equal("Najemca płaci czynsz.", snippet.Text);
        Assert.Empty(snippet.Highlights);
        Assert.True(snippet.TruncatedStart);
        Assert.True(snippet.TruncatedEnd);
    }

    [Fact]
    public void A_long_passage_is_cut_at_a_word_boundary()
    {
        var text = string.Join(' ', Enumerable.Repeat("czynsz", 200));

        var snippet = Snippet.OfPassage(text, new TextChunk(0, text.Length));

        Assert.InRange(snippet.Text.Length, Snippet.PassageLength, Snippet.PassageLength + 20);
        Assert.EndsWith(" czynsz", snippet.Text, StringComparison.Ordinal);
        Assert.False(snippet.TruncatedStart);
        Assert.True(snippet.TruncatedEnd);
    }
}
