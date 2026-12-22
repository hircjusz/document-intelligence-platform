using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Api.Endpoints;

internal static class SearchEndpoints
{
    /// <summary>Global search across Completed documents: exact words (SRCH-1–SRCH-5) or by meaning (SRCH-8).</summary>
    public static IEndpointRouteBuilder MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/search", async (
                string? q,
                string? mode,
                Guid? categoryId,
                int? page,
                int? pageSize,
                SearchService search,
                SemanticSearchService semanticSearch,
                CancellationToken ct) =>
            {
                var paging = PageRequest.Create(page, pageSize);
                var results = mode switch
                {
                    null or "exact" => await search.SearchAsync(q, categoryId, paging, ct),
                    "meaning" => await semanticSearch.SearchAsync(q, categoryId, ct),
                    _ => throw RequestValidationException.For("mode", "Use exact or meaning."),
                };
                return TypedResults.Ok(results.ToContract());
            })
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithTags("Search")
            .WithName("Search")
            .WithSummary("Search documents")
            .WithDescription(
                "mode=exact (the default) finds pages that contain all the words. mode=meaning finds passages close in meaning: " +
                "at most the 20 best documents on one page, with match counts of 0 and no highlights. " +
                "It answers 503 when it is switched off (see /api/features) or temporarily unavailable.");

        return app;
    }
}
