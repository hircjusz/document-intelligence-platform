using System.Diagnostics;
using DocumentIntelligence.Infrastructure.Telemetry;

namespace DocumentIntelligence.Api.Endpoints;

/// <summary>
/// Puts the document ID of <c>/api/documents/{id}</c> requests on the request span and in the log
/// scope, so a document's API calls line up with its processing in the worker (NFR-OPS-1).
/// </summary>
internal sealed class DocumentCorrelationFilter(ILogger<DocumentCorrelationFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (context.HttpContext.GetRouteValue("id") is not string raw || !Guid.TryParse(raw, out var documentId))
        {
            return await next(context);
        }

        DocumentTelemetry.TagDocument(Activity.Current, documentId);
        using (logger.BeginScope(DocumentTelemetry.Scope(documentId)))
        {
            return await next(context);
        }
    }
}
