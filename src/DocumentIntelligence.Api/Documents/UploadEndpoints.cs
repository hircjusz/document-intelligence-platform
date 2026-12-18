namespace DocumentIntelligence.Api.Documents;

/// <summary>Upload endpoint (Stage 1 task 4); read and manage endpoints are in <c>Endpoints/DocumentEndpoints</c>.</summary>
internal static class UploadEndpoints
{
    public static IEndpointRouteBuilder MapUploadEndpoints(this IEndpointRouteBuilder app)
    {
        var documents = app.MapGroup("/api/documents").WithTags("Documents");

        documents.MapPost("/", UploadDocumentEndpoint.HandleAsync)
            .WithName("UploadDocument")
            .DisableAntiforgery()
            .Produces<UploadDocumentResponse>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .AddOpenApiOperationTransformer(UploadDocumentOpenApi.DescribeAsync);

        return app;
    }
}
