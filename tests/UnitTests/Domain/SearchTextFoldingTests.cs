using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.UnitTests.Domain;

public sealed class SearchTextFoldingTests
{
    [Theory]
    [InlineData("płatności", "platnosci")]
    [InlineData("żółw", "zolw")]
    [InlineData("Zażółć gęślą jaźń", "Zazolc gesla jazn")]
    [InlineData("ŁÓDŹ ŚWIĘTOKRZYSKIE", "LODZ SWIETOKRZYSKIE")]
    [InlineData("Invoice 12/2026, NIP: 123-456", "Invoice 12/2026, NIP: 123-456")]
    public void Fold_removes_polish_diacritics_including_l_with_stroke(string input, string expected)
    {
        Assert.Equal(expected, SearchTextFolding.Fold(input));
    }

    [Fact]
    public void Fold_keeps_the_length_of_polish_text()
    {
        const string text = "Zażółć gęślą jaźń";

        Assert.Equal(text.Length, SearchTextFolding.Fold(text).Length);
    }
}
