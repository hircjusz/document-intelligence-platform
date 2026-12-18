namespace DocumentIntelligence.Application.Search;

/// <summary>
/// Full-text search over page text (SQL Server full-text in Infrastructure, ADR 0003).
/// Only Completed documents that are not soft-deleted are searchable (SRCH-1, DOC-8).
/// </summary>
public interface ISearchIndex
{
    Task<SearchIndexResult> SearchAsync(
        string fullTextCondition,
        Guid? categoryId,
        int skip,
        int take,
        CancellationToken cancellationToken);
}

/// <summary>
/// Matching documents, best first, with the text of their matching pages. <see cref="Total"/>
/// counts matching documents with the category filter applied; <see cref="CategoryCounts"/>
/// counts them per category without it, for the filter chips (SRCH-5).
/// </summary>
public sealed record SearchIndexResult(
    int Total,
    IReadOnlyList<SearchIndexDocument> Documents,
    IReadOnlyList<SearchCategoryCount> CategoryCounts);

public sealed record SearchIndexDocument(
    Guid Id,
    string Title,
    Guid? CategoryId,
    string? CategoryName,
    IReadOnlyList<SearchIndexPage> Pages);

public sealed record SearchIndexPage(int PageNumber, string Text);

public sealed record SearchCategoryCount(Guid? CategoryId, string? Name, int Count);
