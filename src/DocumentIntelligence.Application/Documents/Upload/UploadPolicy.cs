namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>Limits applied to every upload, whatever the client (UPL-4, UPL-5).</summary>
public sealed record UploadPolicy
{
    /// <summary>50 MB, the limit the panel also enforces (UPL-4).</summary>
    public const long DefaultMaxFileSizeBytes = 50L * 1024 * 1024;

    public const int MaxTags = 20;

    public const int MaxIdempotencyKeyLength = 100;

    public long MaxFileSizeBytes { get; init; } = DefaultMaxFileSizeBytes;
}
