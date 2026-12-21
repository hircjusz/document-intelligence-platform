using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Documents;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DocumentIntelligence.Api.Endpoints;

/// <summary>Read and manage endpoints for documents (Stage 1 task 7). Upload is in task 4.</summary>
internal static class DocumentEndpoints
{
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var documents = app.MapGroup("/api/documents").WithTags("Documents")
            .AddEndpointFilter<DocumentCorrelationFilter>();

        documents.MapGet("/", ListAsync).WithName("ListDocuments");
        documents.MapGet("/{id:guid}", async (Guid id, DocumentQueries queries, CancellationToken ct) =>
            TypedResults.Ok((await queries.GetDetailsAsync(id, ct)).ToContract()))
            .WithName("GetDocument");
        documents.MapGet("/{id:guid}/status", async (Guid id, DocumentQueries queries, CancellationToken ct) =>
            TypedResults.Ok((await queries.GetStatusAsync(id, ct)).ToContract()))
            .WithName("GetDocumentStatus");
        documents.MapGet("/{id:guid}/text", async (Guid id, DocumentQueries queries, CancellationToken ct) =>
            TypedResults.Ok((await queries.GetTextAsync(id, ct)).Select(p => new PageTextResponse(p.Page, p.Text)).ToList()))
            .WithName("GetDocumentText");
        documents.MapGet("/{id:guid}/search", async (Guid id, string? q, DocumentQueries queries, CancellationToken ct) =>
            TypedResults.Ok((await queries.SearchInDocumentAsync(id, q, ct)).ToContract(q!.Trim())))
            .WithName("SearchInDocument");
        documents.MapGet("/{id:guid}/content", async (Guid id, DocumentContent content, CancellationToken ct) =>
        {
            var file = await content.OpenAsync(id, ct);
            return TypedResults.Stream(file.Content, file.ContentType, file.FileName);
        })
            .WithName("DownloadDocument");
        documents.MapPatch("/{id:guid}", UpdateAsync).WithName("UpdateDocument");
        documents.MapPost("/{id:guid}/reprocess", async (Guid id, ReprocessDocument reprocess, CancellationToken ct) =>
        {
            await reprocess.ExecuteAsync(id, ct);
            return TypedResults.Accepted($"/api/documents/{id}/status", new ProcessingAcceptedResponse(id, "Queued"));
        })
            .WithName("ReprocessDocument");
        documents.MapDelete("/{id:guid}", async (Guid id, DocumentCommands commands, CancellationToken ct) =>
        {
            await commands.DeleteAsync(id, ct);
            return TypedResults.NoContent();
        })
            .WithName("DeleteDocument");
        documents.MapPost("/{id:guid}/restore", async (Guid id, DocumentCommands commands, DocumentQueries queries, CancellationToken ct) =>
        {
            await commands.RestoreAsync(id, ct);
            return TypedResults.Ok((await queries.GetDetailsAsync(id, ct)).ToContract());
        })
            .WithName("RestoreDocument");

        // Reserved for Stage 3 (extracted fields, AI analysis).
        documents.MapGet("/{id:guid}/analysis", (Guid id) => TypedResults.Problem(
            title: "Not implemented",
            detail: "Document analysis is not available in this version of the API.",
            statusCode: StatusCodes.Status501NotImplemented))
            .WithName("GetDocumentAnalysis");

        return app;
    }

    private static async Task<Ok<DocumentListResponse>> ListAsync(
        DocumentQueries queries,
        string? status,
        Guid? categoryId,
        string? sort,
        string? direction,
        int? page,
        int? pageSize,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        DocumentStatusFilter statusFilter = DocumentStatusFilter.All;
        DocumentSort sortBy = DocumentSort.UploadedAt;
        SortDirection? sortDirection = null;

        switch (status?.ToUpperInvariant())
        {
            case null or "" or "ALL": break;
            case "COMPLETED": statusFilter = DocumentStatusFilter.Completed; break;
            case "PROCESSING": statusFilter = DocumentStatusFilter.Processing; break;
            case "FAILED": statusFilter = DocumentStatusFilter.Failed; break;
            default: errors["status"] = ["Use all, completed, processing or failed."]; break;
        }

        switch (sort?.ToUpperInvariant())
        {
            case null or "" or "UPLOADEDAT": break;
            case "TITLE": sortBy = DocumentSort.Title; break;
            default: errors["sort"] = ["Use title or uploadedAt."]; break;
        }

        switch (direction?.ToUpperInvariant())
        {
            case null or "": break;
            case "ASC": sortDirection = SortDirection.Ascending; break;
            case "DESC": sortDirection = SortDirection.Descending; break;
            default: errors["direction"] = ["Use asc or desc."]; break;
        }

        if (errors.Count > 0)
        {
            throw new RequestValidationException(errors);
        }

        // Newest first by default (DOC-2); titles A to Z by default.
        var query = new DocumentListQuery(
            statusFilter,
            categoryId,
            sortBy,
            sortDirection ?? (sortBy == DocumentSort.Title ? SortDirection.Ascending : SortDirection.Descending),
            PageRequest.Create(page, pageSize));

        return TypedResults.Ok((await queries.ListAsync(query, ct)).ToContract());
    }

    private static async Task<Ok<DocumentDetailsResponse>> UpdateAsync(
        Guid id,
        UpdateDocumentRequest request,
        DocumentCommands commands,
        DocumentQueries queries,
        CancellationToken ct)
    {
        await commands.UpdateAsync(id, new DocumentUpdate(request.Title, request.CategoryId, request.Tags), ct);
        return TypedResults.Ok((await queries.GetDetailsAsync(id, ct)).ToContract());
    }
}
