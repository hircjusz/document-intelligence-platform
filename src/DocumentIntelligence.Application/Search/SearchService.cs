using DocumentIntelligence.Application.Common;

namespace DocumentIntelligence.Application.Search;

/// <summary>A page that contains the query, with its match count and a snippet.</summary>
public sealed record SearchPageHit(int Page, int MatchCount, Snippet Snippet);

/// <summary>
/// One search result per document (SRCH-2): the first page with a hit, the number of matches in
/// the whole document, a snippet of the first hit, and every matching page.
/// </summary>
public sealed record SearchResult(
    Guid DocumentId,
    string Title,
    Guid? CategoryId,
    string? CategoryName,
    int Page,
    int MatchCount,
    Snippet Snippet,
    IReadOnlyList<SearchPageHit> Pages);

public sealed record SearchResults(
    string Query,
    IReadOnlyList<SearchResult> Items,
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<SearchCategoryCount> CategoryCounts);

/// <summary>Global search across Completed documents (SRCH-1–SRCH-5).</summary>
public sealed class SearchService(ISearchIndex index)
{
    public async Task<SearchResults> SearchAsync(
        string? text,
        Guid? categoryId,
        PageRequest paging,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paging);
        var query = SearchQuery.Parse(text);

        var found = await index.SearchAsync(query.FullTextCondition, categoryId, paging.Skip, paging.PageSize, cancellationToken);

        var items = found.Documents.Select(document => ToResult(document, query)).ToList();
        return new SearchResults(text!.Trim(), items, found.Total, paging.Page, paging.PageSize, found.CategoryCounts);
    }

    /// <summary>Hits inside one document's pages, with full-page offsets for highlighting (DET-5).</summary>
    public static IReadOnlyList<PageMatches> FindInPages(IEnumerable<(int Page, string Text)> pages, SearchQuery query) =>
        [.. pages
            .Select(page => new PageMatches(page.Page, TextMatcher.FindMatches(page.Text, query)))
            .Where(page => page.Matches.Count > 0)];

    private static SearchResult ToResult(SearchIndexDocument document, SearchQuery query)
    {
        // Full-text search decided that these pages match. If its word breaker split a word
        // differently from TextMatcher, a page can show zero matches; it is still listed.
        var pages = document.Pages
            .OrderBy(p => p.PageNumber)
            .Select(p =>
            {
                var matches = TextMatcher.FindMatches(p.Text, query);
                return new SearchPageHit(p.PageNumber, matches.Count, Snippet.Create(p.Text, matches));
            })
            .ToList();

        var first = pages.FirstOrDefault(p => p.MatchCount > 0) ?? pages.FirstOrDefault()
            ?? new SearchPageHit(1, 0, new Snippet(string.Empty, [], false, false));

        return new SearchResult(
            document.Id,
            document.Title,
            document.CategoryId,
            document.CategoryName,
            first.Page,
            pages.Sum(p => p.MatchCount),
            first.Snippet,
            pages);
    }
}

public sealed record PageMatches(int Page, IReadOnlyList<TextSpan> Matches);
