using DocumentIntelligence.Application.Common;

namespace DocumentIntelligence.Application.Search;

/// <summary>
/// Search by meaning (SRCH-8): the best <see cref="MaxResults"/> documents, each with its closest
/// passage. Results have no word matches, so match counts are 0 and nothing is highlighted.
/// </summary>
/// <param name="index">Finds the closest chunks.</param>
/// <param name="embedder">Null when no embedding service is configured: the feature is off.</param>
public sealed class SemanticSearchService(ISemanticSearchIndex index, ITextEmbedder? embedder = null)
{
    public const int MaxResults = 20;

    // The embedding client retries for minutes, which suits the indexer but not a waiting user.
    private static readonly TimeSpan _embeddingTimeout = TimeSpan.FromSeconds(10);

    public bool IsAvailable => embedder is not null;

    public async Task<SearchResults> SearchAsync(string? text, Guid? categoryId, CancellationToken cancellationToken)
    {
        // The same limits and messages as text search, except the number of words: a question has more.
        var query = text?.Trim() ?? string.Empty;
        if (query.Length > SearchQuery.MaxLength)
        {
            throw RequestValidationException.For("q", $"The search text must be at most {SearchQuery.MaxLength} characters.");
        }

        if (TextFolding.Words(query).Count == 0)
        {
            throw RequestValidationException.For("q", "Enter at least one word to search for.");
        }

        if (embedder is null)
        {
            throw new ServiceUnavailableException("Search by meaning is not switched on. Search for exact words instead.");
        }

        var vector = await EmbedAsync(embedder, query, cancellationToken);
        var found = await index.SearchAsync(vector, embedder.Model, categoryId, MaxResults, cancellationToken);
        return new SearchResults(
            query,
            [.. found.Documents.Select(ToResult)],
            found.Documents.Count,
            Page: 1,
            MaxResults,
            found.CategoryCounts);
    }

    private static async Task<ReadOnlyMemory<float>> EmbedAsync(ITextEmbedder embedder, string query, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_embeddingTimeout);
        try
        {
            return (await embedder.EmbedAsync([query], timeout.Token))[0];
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException("Search by meaning does not answer right now. Try again later or search for exact words.", e);
        }
    }

    private static SearchResult ToResult(SemanticIndexDocument document)
    {
        var snippet = Snippet.OfPassage(document.PageText, document.Chunk);
        return new SearchResult(
            document.Id,
            document.Title,
            document.CategoryId,
            document.CategoryName,
            document.PageNumber,
            MatchCount: 0,
            snippet,
            [new SearchPageHit(document.PageNumber, 0, snippet)]);
    }
}
