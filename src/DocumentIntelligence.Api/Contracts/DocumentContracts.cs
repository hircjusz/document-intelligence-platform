using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Api.Contracts;

// Public API v1 shapes (requirements section 11). Enum values are mapped to stable strings here,
// so renaming a domain enum member never changes the contract.

public sealed record CategoryRef(Guid Id, string Name);

public sealed record DocumentListItemResponse(
    Guid Id,
    string Title,
    string Status,
    CategoryRef? Category,
    int PageCount,
    DateTimeOffset UploadedAt);

public sealed record StatusCountsResponse(int All, int Completed, int Processing, int Failed);

public sealed record CategoryCountResponse(Guid? CategoryId, string? Name, int Count);

public sealed record DocumentCountsResponse(StatusCountsResponse Status, IReadOnlyList<CategoryCountResponse> Categories);

public sealed record DocumentListResponse(
    IReadOnlyList<DocumentListItemResponse> Items,
    int Total,
    int Page,
    int PageSize,
    DocumentCountsResponse Counts);

public sealed record FailureResponse(string Code, string Message, string Advice);

/// <summary>Source is "auto" (detected) or "user" (chosen by a user); confidence only for "auto".</summary>
public sealed record DocumentCategoryResponse(Guid Id, string Name, string Source, double? Confidence);

public sealed record DocumentDetailsResponse(
    Guid Id,
    string Title,
    string Status,
    FailureResponse? Failure,
    DocumentCategoryResponse? Category,
    string Language,
    IReadOnlyList<string> Tags,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int PageCount,
    string UploadedBy,
    DateTimeOffset UploadedAt,
    DateTimeOffset? ProcessedAt);

public sealed record DocumentStatusResponse(
    Guid Id,
    string Status,
    FailureResponse? Failure,
    int PageCount,
    DateTimeOffset? ProcessedAt);

public sealed record PageTextResponse(int Page, string Text);

public sealed record TextSpanResponse(int Start, int Length);

public sealed record PageMatchesResponse(int Page, int MatchCount, IReadOnlyList<TextSpanResponse> Matches);

public sealed record DocumentSearchResponse(string Query, IReadOnlyList<PageMatchesResponse> Pages);

/// <summary>Answer of POST /api/documents/{id}/reprocess: the document is queued again.</summary>
public sealed record ProcessingAcceptedResponse(Guid DocumentId, string Status);

/// <summary>PATCH body: a property that is absent or null is left unchanged.</summary>
public sealed record UpdateDocumentRequest(string? Title, Guid? CategoryId, IReadOnlyList<string>? Tags);

internal static class DocumentMapping
{
    public static string ToContract(this DocumentStatus status) => status switch
    {
        DocumentStatus.Queued => "Queued",
        DocumentStatus.Processing => "Processing",
        DocumentStatus.Completed => "Completed",
        DocumentStatus.Failed => "Failed",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    public static string ToContract(this DocumentLanguage language) => language switch
    {
        DocumentLanguage.Auto => "auto",
        DocumentLanguage.Polish => "pl",
        DocumentLanguage.English => "en",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };

    public static string ToContract(this CategorySource source) => source switch
    {
        CategorySource.Automatic => "auto",
        CategorySource.User => "user",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };

    public static FailureResponse? ToContract(this FailureReason? reason)
    {
        if (reason is not { } value)
        {
            return null;
        }

        var description = FailureDescriptions.Describe(value);
        return new FailureResponse(value.ToString(), description.Message, description.Advice);
    }

    public static DocumentListResponse ToContract(this DocumentList list) => new(
        [.. list.Items.Select(i => new DocumentListItemResponse(
            i.Id,
            i.Title,
            i.Status.ToContract(),
            i.CategoryId is { } id && i.CategoryName is { } name ? new CategoryRef(id, name) : null,
            i.PageCount,
            i.UploadedAt))],
        list.Total,
        list.Page,
        list.PageSize,
        new DocumentCountsResponse(
            new StatusCountsResponse(list.StatusCounts.All, list.StatusCounts.Completed, list.StatusCounts.Processing, list.StatusCounts.Failed),
            [.. list.CategoryCounts.Select(c => new CategoryCountResponse(c.CategoryId, c.Name, c.Count))]));

    public static DocumentDetailsResponse ToContract(this DocumentDetails d) => new(
        d.Id,
        d.Title,
        d.Status.ToContract(),
        d.FailureReason.ToContract(),
        d.Category is { } c ? new DocumentCategoryResponse(c.Id, c.Name, c.Source.ToContract(), c.Confidence) : null,
        d.Language.ToContract(),
        d.Tags,
        d.OriginalFileName,
        d.ContentType,
        d.SizeBytes,
        d.PageCount,
        d.UploadedBy,
        d.UploadedAt,
        d.ProcessedAt);

    public static DocumentStatusResponse ToContract(this DocumentStatusView s) =>
        new(s.Id, s.Status.ToContract(), s.FailureReason.ToContract(), s.PageCount, s.ProcessedAt);
}
