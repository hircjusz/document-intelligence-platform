namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>
/// Thrown on commit when a concurrent upload with the same user and Idempotency-Key won the race.
/// </summary>
public sealed class DuplicateIdempotencyKeyException : Exception
{
    public DuplicateIdempotencyKeyException()
    {
    }

    public DuplicateIdempotencyKeyException(string message)
        : base(message)
    {
    }

    public DuplicateIdempotencyKeyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
