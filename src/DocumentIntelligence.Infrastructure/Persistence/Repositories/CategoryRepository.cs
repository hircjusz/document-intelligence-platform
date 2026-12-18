using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Domain.Categories;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence.Repositories;

internal sealed class CategoryRepository(DocumentIntelligenceDbContext context) : ICategoryRepository
{
    public async Task<IReadOnlyList<CategoryWithCount>> ListWithCountsAsync(CancellationToken cancellationToken)
    {
        // The Documents query filter applies inside the subquery, so deleted documents are not counted.
        var rows = await context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new { Category = c, Count = context.Documents.Count(d => d.CategoryId == c.Id) })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(r => new CategoryWithCount(r.Category, r.Count))];
    }

    public async Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken) =>
        await context.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);

    public Task<Category?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        context.Categories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        context.Categories.AnyAsync(c => c.Id == id, cancellationToken);

    // The database collation is case-insensitive, so this comparison is too (CAT-2).
    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
        context.Categories.AnyAsync(c => c.Name == name && c.Id != exceptId, cancellationToken);

    public void Add(Category category) => context.Categories.Add(category);

    public async Task RemoveAsync(Category category, Guid replacementId, CancellationToken cancellationToken)
    {
        // Soft-deleted documents move too: they may be restored, and the foreign key forbids dangling IDs.
        var documents = await context.Documents
            .IgnoreQueryFilters()
            .Where(d => d.CategoryId == category.Id)
            .ToListAsync(cancellationToken);

        foreach (var document in documents)
        {
            document.ReassignCategory(replacementId);
        }

        context.Categories.Remove(category);
    }
}
