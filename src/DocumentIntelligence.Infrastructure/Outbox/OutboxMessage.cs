namespace DocumentIntelligence.Infrastructure.Outbox;

/// <summary>
/// A message waiting to be sent to the queue, saved in the same transaction as the change that
/// caused it (transactional outbox, NFR-REL-3). <see cref="OutboxDispatcher"/> sends it and sets
/// <see cref="SentAt"/>. A crash between sending and marking can send it twice; consumers are
/// idempotent (NFR-REL-1) and the message ID stays the same.
/// </summary>
internal sealed class OutboxMessage
{
    public const int MaxErrorLength = 1000;

    // Used by EF Core.
    private OutboxMessage()
    {
        Type = string.Empty;
        Payload = string.Empty;
        CorrelationId = string.Empty;
    }

    public OutboxMessage(Guid id, string type, string payload, string correlationId, DateTimeOffset createdAt)
    {
        Id = id;
        Type = type;
        Payload = payload;
        CorrelationId = correlationId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Type { get; private set; }

    /// <summary>JSON body of the message.</summary>
    public string Payload { get; private set; }

    public string CorrelationId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public void MarkSent(DateTimeOffset now)
    {
        Attempts++;
        SentAt = now;
        LastError = null;
    }

    public void MarkFailed(string error)
    {
        Attempts++;
        LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
    }
}
