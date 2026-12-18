namespace DocumentIntelligence.Application.Documents;

/// <summary>Commits all changes of the current request in one transaction.</summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Saves the changes. Throws <see cref="Upload.DuplicateIdempotencyKeyException"/> when a concurrent
    /// upload with the same Idempotency-Key committed first, and <see cref="Common.ConflictException"/>
    /// when another unique rule (for example a category name) is violated by a concurrent request.
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
