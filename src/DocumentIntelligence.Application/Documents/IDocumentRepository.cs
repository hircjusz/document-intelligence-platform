using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents;

/// <summary>Loads and adds documents for commands. Changes are committed by <see cref="IUnitOfWork"/>.</summary>
public interface IDocumentRepository
{
    /// <summary>Returns the document, or null when it does not exist or is soft-deleted.</summary>
    Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Returns the document even when it is soft-deleted (delete and restore, DOC-8).</summary>
    Task<Document?> GetIncludingDeletedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the document with its pages, for the processing worker (pages are replaced on
    /// completion), or null when it does not exist or is soft-deleted.
    /// </summary>
    Task<Document?> GetForProcessingAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Returns up to <paramref name="limit"/> IDs of documents that have been Processing since
    /// before <paramref name="startedBefore"/> (NFR-REL-2), oldest first.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListStuckInProcessingAsync(DateTimeOffset startedBefore, int limit, CancellationToken cancellationToken);

    void Add(Document document);
}
