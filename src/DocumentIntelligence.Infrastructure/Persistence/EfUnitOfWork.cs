using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Infrastructure.Outbox;
using DocumentIntelligence.Infrastructure.Persistence.Configurations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence;

/// <summary>
/// Commits the context in one transaction (SaveChanges is atomic), then wakes the outbox
/// dispatcher when the commit added messages, so they are sent without waiting for the next poll.
/// </summary>
internal sealed class EfUnitOfWork(DocumentIntelligenceDbContext context, OutboxSignal outboxSignal) : IUnitOfWork
{
    // Cannot insert duplicate key row with unique index / Violation of unique constraint.
    private static readonly int[] _uniqueViolations = [2601, 2627];

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var addsOutboxMessages = context.ChangeTracker
            .Entries<OutboxMessage>()
            .Any(e => e.State == EntityState.Added);

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // Discard the stale changes, so the caller can read the data again and retry.
            context.ChangeTracker.Clear();
            throw new ConcurrencyConflictException("The document was changed by someone else. Try again.", exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException sql && _uniqueViolations.Contains(sql.Number))
        {
            if (sql.Message.Contains(UploadIdempotencyKeyConfiguration.PrimaryKeyName, StringComparison.Ordinal))
            {
                throw new DuplicateIdempotencyKeyException("An upload with this Idempotency-Key already exists.", exception);
            }

            throw new ConflictException("The change conflicts with existing data (a name or key is already in use).", exception);
        }

        if (addsOutboxMessages)
        {
            outboxSignal.Notify();
        }
    }
}
