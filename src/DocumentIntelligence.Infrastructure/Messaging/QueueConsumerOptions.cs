namespace DocumentIntelligence.Infrastructure.Messaging;

/// <summary>Configuration section <c>Messaging:Consumer</c>: how the worker receives processing messages.</summary>
public sealed class QueueConsumerOptions
{
    public const string SectionName = "Messaging:Consumer";

    /// <summary>
    /// Deliveries of one message before the document is failed with ProcessingError and the
    /// message is dead-lettered (PRC-6). Keep it at or below the queue's MaxDeliveryCount, so the
    /// worker, not the broker, makes the last attempt.
    /// </summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Messages handled at once per replica. OCR is CPU-bound; scale out with replicas instead.</summary>
    public int MaxConcurrentCalls { get; set; } = 1;

    /// <summary>Wait before a failed message is released for redelivery; doubles with each delivery.</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);

    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long the message lock is renewed while a document is processed. Keep it above
    /// Processing:ExtractionTimeout, since one lock lasts at most five minutes.
    /// </summary>
    public TimeSpan MaxLockRenewal { get; set; } = TimeSpan.FromMinutes(30);
}
