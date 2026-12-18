using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class SearchQueryTests
{
    [Fact]
    public void Words_without_quotes_must_all_appear()
    {
        var query = SearchQuery.Parse("faktura  NIP");

        Assert.Equal("\"faktura\" AND \"NIP\"", query.FullTextCondition);
    }

    [Fact]
    public void Quoted_text_is_one_phrase()
    {
        var query = SearchQuery.Parse("\"termin płatności\" faktura");

        Assert.Equal(2, query.Terms.Count);
        Assert.Equal(["termin", "płatności"], query.Terms[0]);
        Assert.Equal("\"termin płatności\" AND \"faktura\"", query.FullTextCondition);
    }

    [Theory]
    [InlineData("a* OR b", "\"a\" AND \"OR\" AND \"b\"")]
    [InlineData("NEAR((a, b))", "\"NEAR a\" AND \"b\"")]
    [InlineData("\"unbalanced", "\"unbalanced\"")]
    [InlineData("foo-bar", "\"foo bar\"")]
    public void Full_text_operators_cannot_be_injected(string text, string expected)
    {
        Assert.Equal(expected, SearchQuery.Parse(text).FullTextCondition);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"\" ** ,")]
    public void A_query_without_words_is_rejected(string? text)
    {
        var exception = Assert.Throws<RequestValidationException>(() => SearchQuery.Parse(text));

        Assert.True(exception.Errors.ContainsKey("q"));
    }

    [Fact]
    public void Overlong_queries_are_rejected()
    {
        Assert.Throws<RequestValidationException>(() => SearchQuery.Parse(new string('a', SearchQuery.MaxLength + 1)));
    }

    [Fact]
    public void Too_many_terms_are_rejected()
    {
        var text = string.Join(' ', Enumerable.Range(1, SearchQuery.MaxTerms + 1).Select(i => $"w{i}"));

        Assert.Throws<RequestValidationException>(() => SearchQuery.Parse(text));
    }
}
