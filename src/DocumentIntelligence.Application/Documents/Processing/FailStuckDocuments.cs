using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Domain.Documents;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Application.Documents.Processing;

/// <summary>
/// Fails documents left in Processing for longer than <see cref="ProcessingOptions.StuckAfter"/>
/// (NFR-REL-2), for example after a worker was killed and its message was dead-lettered.
/// The user can then "Process again".
/// </summary>
public sealed class FailStuckDocuments(
    IDocumentRepository documents,
    IUnitOfWork unitOfWork,
    IOptions<ProcessingOptions> options,
    TimeProvider time)
{
    private const int BatchSize = 100;

    /// <returns>The number of documents failed.</returns>
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var startedBefore = now - options.Value.StuckAfter;
        var failed = 0;

        foreach (var id in await documents.ListStuckInProcessingAsync(startedBefore, BatchSize, cancellationToken))
        {
            var document = await documents.GetForProcessingAsync(id, cancellationToken);
            if (document is not { Status: DocumentStatus.Processing } || document.ProcessingStartedAt >= startedBefore)
            {
                continue;
            }

            document.Fail(FailureReason.ProcessingError, now);
            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
                failed++;
            }
            catch (ConcurrencyConflictException)
            {
                // A worker finished or restarted it meanwhile; leave it to that worker.
            }
        }

        return failed;
    }
}
