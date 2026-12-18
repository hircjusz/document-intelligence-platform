using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents;

/// <summary>Loads and adds documents for commands. Changes are committed by <see cref="IUnitOfWork"/>.</summary>
public interface IDocumentRepository
{
    /// <summary>Returns the document, or null when it does not exist or is soft-deleted.</summary>
    Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Returns the document even when it is soft-deleted (delete and restore, DOC-8).</summary>
    Task<Document?> GetIncludingDeletedAsync(Guid id, CancellationToken cancellationToken);

    void Add(Document document);
}
