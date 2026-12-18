using DocumentIntelligence.Domain;
using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.UnitTests.Domain;

public sealed class CategoryTests
{
    [Fact]
    public void Other_is_built_in_and_cannot_be_removed()
    {
        var other = Category.CreateOther();

        Assert.Equal(Category.OtherId, other.Id);
        Assert.True(other.IsBuiltIn);
        Assert.Throws<DomainException>(other.EnsureCanBeRemoved);
    }

    [Fact]
    public void A_user_category_can_be_removed()
    {
        var category = Category.Create(Guid.NewGuid(), "Receipts", []);

        category.EnsureCanBeRemoved();

        Assert.False(category.IsBuiltIn);
    }

    [Fact]
    public void Keywords_are_parsed_from_comma_separated_text_trimmed_and_distinct()
    {
        var keywords = Category.ParseKeywords(" faktura, VAT ,, termin płatności, vat ");

        Assert.Equal(["faktura", "VAT", "termin płatności"], keywords);
    }

    [Fact]
    public void Name_is_required_and_trimmed()
    {
        var category = Category.Create(Guid.NewGuid(), "  Receipts ", []);

        Assert.Equal("Receipts", category.Name);
        Assert.Throws<ArgumentException>(() => category.Rename(" "));
    }
}
