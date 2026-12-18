using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.UnitTests.Application.Processing;

public sealed class TextQualityTests
{
    private static readonly ProcessingOptions _options = new() { MinimumConfidence = 0.6, MinimumCharacters = 20 };

    [Fact]
    public void A_text_layer_is_always_trusted() =>
        Assert.Null(TextQuality.Assess([Page("Faktura VAT nr 2026/12/001", TextSource.TextLayer, 1)], _options));

    [Fact]
    public void Confident_recognized_text_is_kept() =>
        Assert.Null(TextQuality.Assess([Page("Termin płatności 14 dni od daty", TextSource.Recognition, 0.82)], _options));

    [Fact]
    public void Confidence_is_weighted_by_characters()
    {
        // 30 confident characters outweigh 2 doubtful ones.
        var pages = new[]
        {
            Page(new string('a', 30), TextSource.Recognition, 0.9),
            Page("xy", TextSource.Recognition, 0.1),
        };

        Assert.Null(TextQuality.Assess(pages, _options));
    }

    [Fact]
    public void Low_confidence_is_unreadable() =>
        Assert.Equal(
            FailureReason.Unreadable,
            TextQuality.Assess([Page("Fktra VT nr 2O26 trmn pltnsc", TextSource.Recognition, 0.4)], _options));

    [Fact]
    public void Too_few_characters_are_unreadable() =>
        Assert.Equal(FailureReason.Unreadable, TextQuality.Assess([Page("OK", TextSource.Recognition, 0.99)], _options));

    [Fact]
    public void No_pages_are_unreadable() =>
        Assert.Equal(FailureReason.Unreadable, TextQuality.Assess([], _options));

    [Fact]
    public void Punctuation_and_spaces_do_not_count_as_text() =>
        Assert.Equal(4, TextQuality.CountLettersAndDigits(" Ł-ó . 1 2 "));

    private static ExtractedPage Page(string text, TextSource source, double confidence) => new(1, text, source, confidence);
}
