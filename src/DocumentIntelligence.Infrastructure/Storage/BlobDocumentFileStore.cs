using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using DocumentIntelligence.Application.Documents;

namespace DocumentIntelligence.Infrastructure.Storage;

/// <summary>
/// Original files in a private Blob container, one blob per document named by the document ID
/// (never by the client's file name).
/// </summary>
internal sealed class BlobDocumentFileStore(BlobContainerClient container, bool createContainerIfMissing) : IDocumentFileStore, IDisposable
{
    private readonly SemaphoreSlim _containerGate = new(1, 1);
    private volatile bool _containerReady = !createContainerIfMissing;

    public async Task SaveAsync(Guid documentId, Stream content, string contentType, CancellationToken cancellationToken)
    {
        await EnsureContainerAsync(cancellationToken).ConfigureAwait(false);

        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            // Never overwrite: a document's original is written once.
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
        };

        // A non-seekable stream is uploaded in blocks as it is read, without buffering the whole file.
        await BlobFor(documentId).UploadAsync(content, options, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Stream?> OpenReadAsync(Guid documentId, CancellationToken cancellationToken)
    {
        try
        {
            return await BlobFor(documentId).OpenReadAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (RequestFailedException e) when (e.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteAsync(Guid documentId, CancellationToken cancellationToken)
    {
        try
        {
            await BlobFor(documentId).DeleteIfExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (RequestFailedException e) when (e.Status == 404)
        {
            // The container itself does not exist: nothing to delete.
        }
    }

    public void Dispose() => _containerGate.Dispose();

    /// <summary>
    /// For the readiness check: true when the container answers and exists. A container that is
    /// created on first use (local emulator) only has to answer. Failures to reach the service throw.
    /// </summary>
    internal async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
    {
        var exists = await container.ExistsAsync(cancellationToken).ConfigureAwait(false);
        return exists.Value || createContainerIfMissing;
    }

    internal static string BlobName(Guid documentId) => documentId.ToString("D");

    private BlobClient BlobFor(Guid documentId) => container.GetBlobClient(BlobName(documentId));

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (_containerReady)
        {
            return;
        }

        await _containerGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_containerReady)
            {
                await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                _containerReady = true;
            }
        }
        finally
        {
            _containerGate.Release();
        }
    }
}
