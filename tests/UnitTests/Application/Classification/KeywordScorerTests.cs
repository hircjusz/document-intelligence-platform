using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.UnitTests.Application.Classification;

public sealed class KeywordScorerTests
{
    private static readonly Guid _invoices = Guid.NewGuid();
    private static readonly Guid _contracts = Guid.NewGuid();
    private static readonly Guid _courtFilings = Guid.NewGuid();
    private static readonly Guid _hrDocuments = Guid.NewGuid();

    // The seed set (CAT-4).
    private static readonly CategoryKeywords[] _seed =
    [
        new(_invoices, ["faktura", "VAT", "termin płatności", "NIP"]),
        new(_contracts, ["umowa", "strony", "wynagrodzenie"]),
        new(_courtFilings, ["sygn. akt", "sąd", "pozew", "wyrok"]),
        new(_hrDocuments, ["świadectwo pracy", "zatrudnienie", "urlop"]),
    ];

    [Fact]
    public void Faktura_and_NIP_land_in_invoices()
    {
        // PRC-8 acceptance: a document containing "faktura" and "NIP" lands in _invoices.
        var result = Classify("Faktura nr 2026/12/001", "Sprzedawca, NIP 123-456-78-90");

        Assert.Equal(new ClassificationResult(_invoices, 0.75), result);
    }

    [Fact]
    public void Another_category_s_keyword_lowers_the_confidence()
    {
        // The OCR worker's text PDF fixture: "Strona" (page) matches the Contracts keyword "strony".
        var result = Classify(
            "Faktura VAT nr 2026/12/001\nSprzedawca: Przykładowa Spółka z o.o.\nNIP 123-456-78-90\nTermin płatności: 14 dni",
            "Strona druga: warunki dostawy");

        Assert.Equal(new ClassificationResult(_invoices, 0.75), result); // 0.9375 × 4 of 5 occurrences
    }

    [Fact]
    public void More_matched_keywords_mean_more_confidence()
    {
        var one = Classify("Faktura nr 1");
        var four = Classify("Faktura VAT nr 1, NIP 123, termin płatności 14 dni");

        Assert.Equal(new ClassificationResult(_invoices, 0.5), one);
        Assert.Equal(new ClassificationResult(_invoices, 0.94), four);
    }

    [Theory]
    [InlineData("Strony zawierają umowę o dzieło", "umowa")]
    [InlineData("Treść umowy", "umowa")]
    [InlineData("W umowie przewidziano", "umowa")]
    [InlineData("TERMIN PLATNOSCI: 7 DNI", "termin płatności")]
    [InlineData("terminu płatności nie dotrzymano", "termin płatności")]
    [InlineData("Sąd Rejonowy w Krakowie", "sąd")]
    [InlineData("w sądzie", "sąd")]
    [InlineData("Sygn. akt I C 123/26", "sygn. akt")]
    [InlineData("na fakturze", "faktura")]
    public void Matches_inflected_forms_case_and_accents_insensitively(string text, string keyword)
    {
        var score = Assert.Single(KeywordScorer.Score([text], [new CategoryKeywords(_invoices, [keyword])]));

        Assert.Equal(1, score.MatchedKeywords);
    }

    [Theory]
    [InlineData("zasada równości", "sąd")]
    [InlineData("aktualny cennik", "akt")]
    [InlineData("prywatny", "VAT")]
    [InlineData("termin dostawy, warunki płatności", "termin płatności")]
    [InlineData("fakturowania", "faktura")]
    [InlineData("an invoice", "in")]
    public void Does_not_match_other_words_that_merely_contain_the_keyword(string text, string keyword)
    {
        var score = Assert.Single(KeywordScorer.Score([text], [new CategoryKeywords(_invoices, [keyword])]));

        Assert.Equal(0, score.MatchedKeywords);
    }

    [Fact]
    public void A_phrase_does_not_span_two_pages()
    {
        var score = Assert.Single(KeywordScorer.Score(["Termin"], [new CategoryKeywords(_invoices, ["termin płatności"])]));
        var split = Assert.Single(KeywordScorer.Score(["Termin", "płatności"], [new CategoryKeywords(_invoices, ["termin płatności"])]));

        Assert.Equal(0, score.MatchedKeywords);
        Assert.Equal(0, split.MatchedKeywords);
    }

    [Fact]
    public void Counts_occurrences_on_every_page()
    {
        var score = Assert.Single(KeywordScorer.Score(["umowa, umowy", "umowie"], [new CategoryKeywords(_contracts, ["umowa"])]));

        Assert.Equal(new CategoryScore(_contracts, 1, 3), score);
    }

    [Fact]
    public void More_different_keywords_beat_more_occurrences()
    {
        // _contracts: "umowa" 3 times; _invoices: "faktura" and "NIP" once each.
        var result = Classify("Umowa, umowa, umowa. Faktura, NIP 123.");

        Assert.Equal(_invoices, result.CategoryId);
        Assert.Equal(0.3, result.Confidence); // 0.75 × 2 of 5 occurrences
    }

    [Fact]
    public void A_tie_on_keywords_is_broken_by_occurrences()
    {
        var result = Classify("Umowa i aneks do umowy; faktura w załączniku.");

        Assert.Equal(_contracts, result.CategoryId);
        Assert.Equal(0.33, result.Confidence); // 0.5 × 2 of 3 occurrences
    }

    [Fact]
    public void A_full_tie_goes_to_other()
    {
        var result = Classify("Umowa i faktura.");

        Assert.Equal(ClassificationResult.Other, result);
        Assert.Equal(Category.OtherId, result.CategoryId);
        Assert.Equal(0, result.Confidence);
    }

    [Fact]
    public void No_match_goes_to_other()
    {
        Assert.Equal(ClassificationResult.Other, Classify("Lista zakupów: mleko, chleb, masło."));
        Assert.Equal(ClassificationResult.Other, Classify(string.Empty));
        Assert.Equal(ClassificationResult.Other, KeywordScorer.Classify(["Faktura VAT"], []));
    }

    [Fact]
    public void Blank_keywords_are_ignored()
    {
        var score = Assert.Single(KeywordScorer.Score(["Faktura"], [new CategoryKeywords(_invoices, [" ", "--", "faktura"])]));

        Assert.Equal(new CategoryScore(_invoices, 1, 1), score);
    }

    private static ClassificationResult Classify(params string[] pages) => KeywordScorer.Classify(pages, _seed);
}
