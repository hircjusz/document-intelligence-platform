using System.Diagnostics;

namespace DocumentIntelligence.Infrastructure.Telemetry;

/// <summary>
/// Names that let one document be followed through the logs and traces of the API, the queue and
/// the worker (NFR-OPS-1): the log scope property <see cref="DocumentIdProperty"/> and the span
/// attribute <see cref="DocumentIdTag"/> carry the document ID, which is also the queue message's
/// correlation ID.
/// </summary>
public static class DocumentTelemetry
{
    /// <summary>The platform's activity source; its name matches the hosts' <c>DocumentIntelligence.*</c> source filter.</summary>
    public const string ActivitySourceName = "DocumentIntelligence.Processing";

    /// <summary>Span attribute with the document ID.</summary>
    public const string DocumentIdTag = "docintel.document.id";

    /// <summary>Log scope property with the document ID.</summary>
    public const string DocumentIdProperty = "DocumentId";

    internal static readonly ActivitySource Source = new(ActivitySourceName);

    /// <summary>Adds the document ID to a span (no-op when nothing is recording).</summary>
    public static void TagDocument(Activity? activity, Guid documentId) =>
        activity?.SetTag(DocumentIdTag, documentId.ToString("D"));

    /// <summary>A log scope state with the document ID.</summary>
    public static Dictionary<string, object> Scope(Guid documentId) => new() { [DocumentIdProperty] = documentId };
}
