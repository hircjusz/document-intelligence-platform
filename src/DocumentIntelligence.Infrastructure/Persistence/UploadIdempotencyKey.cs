namespace DocumentIntelligence.Infrastructure.Persistence;

/// <summary>An Idempotency-Key a user sent with an upload, and the document it created (UPL-7).</summary>
internal sealed class UploadIdempotencyKey
{
    public const int MaxUploadedByLength = 200;

    // Used by EF Core.
    private UploadIdempotencyKey()
    {
        UploadedBy = string.Empty;
        Key = string.Empty;
    }

    public UploadIdempotencyKey(string uploadedBy, string key, Guid documentId, DateTimeOffset createdAt)
    {
        UploadedBy = uploadedBy;
        Key = key;
        DocumentId = documentId;
        CreatedAt = createdAt;
    }

    public string UploadedBy { get; private set; }

    public string Key { get; private set; }

    public Guid DocumentId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
