namespace DocumentIntelligence.Application.Documents;

/// <summary>Commits all changes of the current request in one transaction.</summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Saves the changes. Throws <see cref="Common.ConflictException"/> when a unique rule
    /// (for example a category name) is violated by a concurrent request.
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
