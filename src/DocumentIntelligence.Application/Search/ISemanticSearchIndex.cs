namespace DocumentIntelligence.Application.Search;

/// <summary>
/// Finds the stored page chunks closest in meaning to a query vector (SRCH-8, ADR 0017).
/// Like full-text search, it covers only Completed documents that are not soft-deleted.
/// </summary>
public interface ISemanticSearchIndex
{
    /// <param name="query">The embedded query.</param>
    /// <param name="model">The model behind <paramref name="query"/>; chunks of other models are left out.</param>
    /// <param name="categoryId">Limits the documents to one category.</param>
    /// <param name="take">The most documents to return.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task<SemanticIndexResult> SearchAsync(
        ReadOnlyMemory<float> query,
        string model,
        Guid? categoryId,
        int take,
        CancellationToken cancellationToken);
}

/// <summary>
/// The closest documents, best first. Every document is more or less close to a query, so
/// <see cref="CategoryCounts"/> counts all documents that can be found, ignoring the category filter.
/// </summary>
public sealed record SemanticIndexResult(
    IReadOnlyList<SemanticIndexDocument> Documents,
    IReadOnlyList<SearchCategoryCount> CategoryCounts);

/// <summary>A document with its closest chunk and the text of the page that holds it.</summary>
public sealed record SemanticIndexDocument(
    Guid Id,
    string Title,
    Guid? CategoryId,
    string? CategoryName,
    int PageNumber,
    string PageText,
    TextChunk Chunk);
