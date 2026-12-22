using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Api.Endpoints;

internal static class FeatureEndpoints
{
    public static IEndpointRouteBuilder MapFeatureEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/features", (SemanticSearchService semanticSearch, QuestionService questions) =>
                TypedResults.Ok(new FeaturesResponse(semanticSearch.IsAvailable, questions.IsAvailable)))
            .WithTags("Features")
            .WithName("GetFeatures")
            .WithSummary("Optional features that are switched on");

        return app;
    }
}
