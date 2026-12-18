namespace DocumentIntelligence.Application.Documents;

/// <summary>
/// Message on the processing queue asking a worker to extract the text of a document.
/// Delivery is at least once, so the worker must handle a repeated message (NFR-REL-1).
/// </summary>
/// <param name="DocumentId">The document to process.</param>
/// <param name="RequestId">Unique per request; identical for redeliveries of the same request.</param>
/// <param name="RequestedAt">When the request was recorded.</param>
public sealed record ProcessDocument(Guid DocumentId, Guid RequestId, DateTimeOffset RequestedAt)
{
    /// <summary>Message type name used on the queue.</summary>
    public const string MessageType = "ProcessDocument";
}
