using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents;

/// <summary>Status filter of the documents list (DOC-3). Processing includes Queued.</summary>
public enum DocumentStatusFilter
{
    All = 0,
    Completed = 1,
    Processing = 2,
    Failed = 3,
}

public enum DocumentSort
{
    UploadedAt = 0,
    Title = 1,
}

public enum SortDirection
{
    Descending = 0,
    Ascending = 1,
}

public sealed record DocumentListQuery(
    DocumentStatusFilter Status,
    Guid? CategoryId,
    DocumentSort Sort,
    SortDirection Direction,
    PageRequest Paging);

public sealed record DocumentListItem(
    Guid Id,
    string Title,
    DocumentStatus Status,
    Guid? CategoryId,
    string? CategoryName,
    int PageCount,
    DateTimeOffset UploadedAt);

/// <summary>Counts for the status chips (DOC-3); Processing includes Queued.</summary>
public sealed record DocumentStatusCounts(int All, int Completed, int Processing, int Failed);

public sealed record CategoryDocumentCount(Guid CategoryId, string Name, int Count);

/// <summary>
/// One page of the documents list. <see cref="Total"/> counts the documents that match the filters;
/// the status and category counts cover all documents, so the chips do not change with the filter.
/// </summary>
public sealed record DocumentList(
    IReadOnlyList<DocumentListItem> Items,
    int Total,
    int Page,
    int PageSize,
    DocumentStatusCounts StatusCounts,
    IReadOnlyList<CategoryDocumentCount> CategoryCounts);

public sealed record DocumentCategory(Guid Id, string Name, CategorySource Source, double? Confidence);

public sealed record DocumentDetails(
    Guid Id,
    string Title,
    DocumentStatus Status,
    FailureReason? FailureReason,
    DocumentCategory? Category,
    DocumentLanguage Language,
    IReadOnlyList<string> Tags,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int PageCount,
    string UploadedBy,
    DateTimeOffset UploadedAt,
    DateTimeOffset? ProcessedAt);

public sealed record DocumentStatusView(
    Guid Id,
    DocumentStatus Status,
    FailureReason? FailureReason,
    int PageCount,
    DateTimeOffset? ProcessedAt);

public sealed record PageText(int Page, string Text);

public sealed record DocumentFile(Stream Content, string ContentType, string FileName);
