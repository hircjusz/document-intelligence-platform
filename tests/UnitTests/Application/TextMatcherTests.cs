using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class TextMatcherTests
{
    private const string _text = "Termin płatności upływa 31 grudnia. Na drodze leżał żółw. Termin   PŁATNOŚCI minął.";

    [Theory]
    [InlineData("platnosci")]
    [InlineData("PŁATNOŚCI")]
    [InlineData("płatności")]
    public void Matching_ignores_case_and_polish_diacritics(string query)
    {
        var matches = TextMatcher.FindMatches(_text, SearchQuery.Parse(query));

        Assert.Equal(2, matches.Count);
        Assert.All(matches, m => Assert.Equal("płatności", _text.Substring(m.Start, m.Length), ignoreCase: true));
    }

    [Theory]
    [InlineData("zolw", "żółw")]
    [InlineData("lezal", "leżał")]
    public void Letters_without_decomposition_are_folded_too(string query, string expected)
    {
        var match = Assert.Single(TextMatcher.FindMatches(_text, SearchQuery.Parse(query)));

        Assert.Equal(expected, _text.Substring(match.Start, match.Length));
    }

    [Fact]
    public void A_phrase_matches_adjacent_words_across_whitespace_and_spans_them()
    {
        var matches = TextMatcher.FindMatches(_text, SearchQuery.Parse("\"termin platnosci\""));

        Assert.Equal(["Termin płatności", "Termin   PŁATNOŚCI"], matches.Select(m => _text.Substring(m.Start, m.Length)));
    }

    [Fact]
    public void A_phrase_does_not_match_words_that_are_apart()
    {
        Assert.Empty(TextMatcher.FindMatches("Termin zapłaty i warunki płatności.", SearchQuery.Parse("\"termin płatności\"")));
    }

    [Fact]
    public void Only_whole_words_match()
    {
        Assert.Empty(TextMatcher.FindMatches("Fakturowanie", SearchQuery.Parse("faktura")));
    }

    [Fact]
    public void Matches_of_several_terms_are_ordered_and_do_not_overlap()
    {
        var matches = TextMatcher.FindMatches(_text, SearchQuery.Parse("płatności \"termin płatności\" grudnia"));

        Assert.Equal(
            ["Termin płatności", "grudnia", "Termin   PŁATNOŚCI"],
            matches.Select(m => _text.Substring(m.Start, m.Length)));
    }
}
