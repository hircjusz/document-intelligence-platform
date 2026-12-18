using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.Application.Categories;

/// <summary>Categories for commands, plus their document counts for the Categories screen.</summary>
public interface ICategoryRepository
{
    /// <summary>All categories ordered by name, each with the number of documents in it (deleted ones excluded).</summary>
    Task<IReadOnlyList<CategoryWithCount>> ListWithCountsAsync(CancellationToken cancellationToken);

    /// <summary>All categories, untracked, for read-only use such as classification (PRC-8).</summary>
    Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken);

    Task<Category?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>True when another category already has this name, compared case-insensitively (CAT-2).</summary>
    Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken);

    void Add(Category category);

    /// <summary>
    /// Removes the category after moving all its documents, soft-deleted ones included, to
    /// <paramref name="replacementId"/> (CAT-3). Committed by the unit of work.
    /// </summary>
    Task RemoveAsync(Category category, Guid replacementId, CancellationToken cancellationToken);
}

public sealed record CategoryWithCount(Category Category, int DocumentCount);
