namespace DocumentIntelligence.Application.Documents;

/// <summary>
/// Stores the original uploaded files, one per document (Blob Storage in Infrastructure).
/// Files are private; clients download them only through the API (NFR-SEC-4).
/// </summary>
public interface IDocumentFileStore
{
    /// <summary>
    /// Streams <paramref name="content"/> to storage as the original file of the document, without
    /// buffering it in memory (NFR-PERF-1). Fails if a file for the document already exists.
    /// </summary>
    Task SaveAsync(Guid documentId, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>Opens the original file for reading, or returns null when it does not exist.</summary>
    Task<Stream?> OpenReadAsync(Guid documentId, CancellationToken cancellationToken);

    /// <summary>Deletes the original file; deleting a file that does not exist is a no-op.</summary>
    Task DeleteAsync(Guid documentId, CancellationToken cancellationToken);
}
