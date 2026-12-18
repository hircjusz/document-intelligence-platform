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
    private const int UniqueIndexViolation = 2601;
    private const int PrimaryKeyViolation = 2627;

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var addsOutboxMessages = context.ChangeTracker
            .Entries<OutboxMessage>()
            .Any(e => e.State == EntityState.Added);

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException e) when (IsIdempotencyKeyConflict(e))
        {
            throw new DuplicateIdempotencyKeyException("An upload with this Idempotency-Key already exists.", e);
        }

        if (addsOutboxMessages)
        {
            outboxSignal.Notify();
        }
    }

    private static bool IsIdempotencyKeyConflict(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: UniqueIndexViolation or PrimaryKeyViolation } sql
        && sql.Message.Contains(UploadIdempotencyKeyConfiguration.PrimaryKeyName, StringComparison.Ordinal);
}
