using DocumentIntelligence.Application.Documents;

namespace DocumentIntelligence.Infrastructure;

// Placeholders until the Blob Storage and outbox adapters of Stage 1 task 4 are merged. They keep
// the host's dependency validation happy; only download and "Process again" fail, with a clear
// message. AddInfrastructure registers them with TryAdd, so a real adapter registered first wins.
// Delete this file when task 4's adapters are in.

internal sealed class PendingDocumentFileStore : IDocumentFileStore
{
    public Task<Stream?> OpenReadAsync(Guid documentId, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The document file store is not configured yet (Stage 1 task 4).");
}

internal sealed class PendingProcessingRequests : IProcessingRequests
{
    public void Request(Guid documentId) =>
        throw new NotSupportedException("Processing requests are not configured yet (Stage 1 task 4).");
}
