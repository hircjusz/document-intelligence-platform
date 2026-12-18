using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.UnitTests.Application.Classification;

public sealed class KeywordDocumentClassifierTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Uses_the_current_categories_and_their_keywords()
    {
        var invoices = Category.Create(Guid.NewGuid(), "Invoices", ["faktura", "NIP"]);
        var empty = Category.Create(Guid.NewGuid(), "Empty", []);
        var categories = new ListOnlyCategories([invoices, empty, Category.CreateOther()]);

        var result = await new KeywordDocumentClassifier(categories).ClassifyAsync(["Faktura", "NIP 1"], Cancellation);

        Assert.Equal(new ClassificationResult(invoices.Id, 0.75), result);
    }

    [Fact]
    public async Task Changed_keywords_apply_to_the_next_document()
    {
        var invoices = Category.Create(Guid.NewGuid(), "Invoices", ["faktura"]);
        var classifier = new KeywordDocumentClassifier(new ListOnlyCategories([invoices, Category.CreateOther()]));
        Assert.Equal(ClassificationResult.Other, await classifier.ClassifyAsync(["Rachunek nr 5"], Cancellation));

        invoices.ChangeKeywords(["faktura", "rachunek"]);

        Assert.Equal(invoices.Id, (await classifier.ClassifyAsync(["Rachunek nr 5"], Cancellation)).CategoryId);
    }

    private sealed class ListOnlyCategories(IReadOnlyList<Category> items) : ICategoryRepository
    {
        public Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken) => Task.FromResult(items);

        public Task<IReadOnlyList<CategoryWithCount>> ListWithCountsAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Category?> GetAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Category category) => throw new NotSupportedException();

        public Task RemoveAsync(Category category, Guid replacementId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
