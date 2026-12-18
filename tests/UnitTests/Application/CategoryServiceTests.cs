using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class CategoryServiceTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly FakeCategories _categories = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private CategoryService Service => new(_categories, _unitOfWork);

    [Fact]
    public async Task Create_trims_the_name_and_drops_blank_keywords()
    {
        var created = await Service.CreateAsync(new CategoryInput("  Receipts ", ["paragon", " ", "NIP"]), Cancellation);

        Assert.Equal("Receipts", created.Name);
        Assert.Equal(["paragon", "NIP"], created.Keywords);
        Assert.False(created.IsBuiltIn);
        Assert.Equal(1, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_name_and_saves_nothing()
    {
        _categories.Add(Category.Create(Guid.NewGuid(), "Invoices", []));

        var exception = await Assert.ThrowsAsync<RequestValidationException>(
            () => Service.CreateAsync(new CategoryInput("INVOICES", null), Cancellation));

        Assert.True(exception.Errors.ContainsKey("name"));
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Create_requires_a_name(string? name)
    {
        var exception = await Assert.ThrowsAsync<RequestValidationException>(
            () => Service.CreateAsync(new CategoryInput(name, null), Cancellation));

        Assert.True(exception.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task Update_may_keep_the_same_name_with_other_casing()
    {
        var category = Category.Create(Guid.NewGuid(), "Invoices", []);
        _categories.Add(category);

        var updated = await Service.UpdateAsync(category.Id, new CategoryInput("invoices", ["faktura"]), Cancellation);

        Assert.Equal("invoices", updated.Name);
        Assert.Equal(["faktura"], updated.Keywords);
    }

    [Fact]
    public async Task Delete_moves_documents_to_other()
    {
        var category = Category.Create(Guid.NewGuid(), "Invoices", []);
        _categories.Add(category);

        await Service.DeleteAsync(category.Id, Cancellation);

        Assert.Equal((category.Id, Category.OtherId), _categories.Removed);
        Assert.Equal(1, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Other_cannot_be_deleted()
    {
        _categories.Add(Category.CreateOther());

        await Assert.ThrowsAsync<ConflictException>(() => Service.DeleteAsync(Category.OtherId, Cancellation));
        Assert.Null(_categories.Removed);
    }

    [Fact]
    public async Task Unknown_categories_are_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Service.DeleteAsync(Guid.NewGuid(), Cancellation));
        await Assert.ThrowsAsync<NotFoundException>(
            () => Service.UpdateAsync(Guid.NewGuid(), new CategoryInput("x", null), Cancellation));
    }

    private sealed class FakeCategories : ICategoryRepository
    {
        private readonly List<Category> _items = [];

        public (Guid Removed, Guid Replacement)? Removed { get; private set; }

        public Task<IReadOnlyList<CategoryWithCount>> ListWithCountsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CategoryWithCount>>([.. _items.Select(c => new CategoryWithCount(c, 0))]);

        public Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Category>>([.. _items]);

        public Task<Category?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_items.SingleOrDefault(c => c.Id == id));

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_items.Any(c => c.Id == id));

        public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
            Task.FromResult(_items.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase) && c.Id != exceptId));

        public void Add(Category category) => _items.Add(category);

        public Task RemoveAsync(Category category, Guid replacementId, CancellationToken cancellationToken)
        {
            _items.Remove(category);
            Removed = (category.Id, replacementId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            Saves++;
            return Task.CompletedTask;
        }
    }
}
