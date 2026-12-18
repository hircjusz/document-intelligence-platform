namespace DocumentIntelligence.Infrastructure.Messaging;

/// <summary>Sends outbox messages to the processing queue.</summary>
internal interface IProcessingQueue
{
    /// <param name="messageId">Stable per outbox row, so a resend carries the same ID.</param>
    /// <param name="type">Message type, sent as the subject.</param>
    /// <param name="jsonPayload">The JSON body.</param>
    /// <param name="correlationId">The document ID, for tracing across API, queue and worker.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    Task SendAsync(string messageId, string type, string jsonPayload, string correlationId, CancellationToken cancellationToken);
}
