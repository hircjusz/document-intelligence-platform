namespace DocumentIntelligence.Api.Documents;

internal static class DocumentEndpoints
{
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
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
