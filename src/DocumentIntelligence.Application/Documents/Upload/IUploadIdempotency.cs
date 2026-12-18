namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>
/// Remembers which document an <c>Idempotency-Key</c> created, per user, so a retried upload
/// returns the first result instead of creating a second document (UPL-7).
/// </summary>
public interface IUploadIdempotency
{
    /// <summary>Returns the document created earlier with this key by this user, or null.</summary>
    Task<Guid?> FindDocumentAsync(string uploadedBy, string key, CancellationToken cancellationToken);

    /// <summary>Records the key in the current unit of work.</summary>
    void Remember(string uploadedBy, string key, Guid documentId);
}
