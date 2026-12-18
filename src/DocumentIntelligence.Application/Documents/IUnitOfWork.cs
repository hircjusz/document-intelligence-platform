namespace DocumentIntelligence.Application.Documents;

/// <summary>Commits all changes recorded through the repositories and ports in one transaction.</summary>
public interface IUnitOfWork
{
    /// <exception cref="Upload.DuplicateIdempotencyKeyException">
    /// Another upload with the same Idempotency-Key was committed first.
    /// </exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
