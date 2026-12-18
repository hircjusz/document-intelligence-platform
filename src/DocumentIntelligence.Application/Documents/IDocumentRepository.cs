using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents;

/// <summary>Loads and adds documents; changes are committed by <see cref="IUnitOfWork"/>.</summary>
public interface IDocumentRepository
{
    /// <summary>Returns the document, or null when it does not exist or is soft-deleted.</summary>
    Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(Document document);

    /// <summary>True when a category with this ID exists.</summary>
    Task<bool> CategoryExistsAsync(Guid categoryId, CancellationToken cancellationToken);
}
