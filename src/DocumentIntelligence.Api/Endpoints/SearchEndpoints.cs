using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Api.Endpoints;

internal static class SearchEndpoints
{
    /// <summary>Global full-text search across Completed documents (SRCH-1–SRCH-5).</summary>
    public static IEndpointRouteBuilder MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/search", async (
                string? q,
                Guid? categoryId,
                int? page,
                int? pageSize,
                SearchService search,
                CancellationToken ct) =>
            TypedResults.Ok((await search.SearchAsync(q, categoryId, PageRequest.Create(page, pageSize), ct)).ToContract()))
            .WithTags("Search")
            .WithName("Search");

        return app;
    }
}
