using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Api.Contracts;

/// <summary>Snippet text with match offsets relative to it; the flags say whether text was cut off.</summary>
public sealed record SnippetResponse(string Text, IReadOnlyList<TextSpanResponse> Highlights, bool TruncatedStart, bool TruncatedEnd);

public sealed record SearchPageResponse(int Page, int MatchCount);

public sealed record SearchResultResponse(
    Guid DocumentId,
    string Title,
    CategoryRef? Category,
    int Page,
    int MatchCount,
    SnippetResponse Snippet,
    IReadOnlyList<SearchPageResponse> Pages);

public sealed record SearchResponse(
    string Query,
    IReadOnlyList<SearchResultResponse> Items,
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<CategoryCountResponse> CategoryCounts);

internal static class SearchMapping
{
    public static SearchResponse ToContract(this SearchResults results) => new(
        results.Query,
        [.. results.Items.Select(r => new SearchResultResponse(
            r.DocumentId,
            r.Title,
            r.CategoryId is { } id && r.CategoryName is { } name ? new CategoryRef(id, name) : null,
            r.Page,
            r.MatchCount,
            r.Snippet.ToContract(),
            [.. r.Pages.Select(p => new SearchPageResponse(p.Page, p.MatchCount))]))],
        results.Total,
        results.Page,
        results.PageSize,
        [.. results.CategoryCounts.Select(c => new CategoryCountResponse(c.CategoryId, c.Name, c.Count))]);

    public static SnippetResponse ToContract(this Snippet snippet) => new(
        snippet.Text,
        [.. snippet.Highlights.Select(h => new TextSpanResponse(h.Start, h.Length))],
        snippet.TruncatedStart,
        snippet.TruncatedEnd);

    public static DocumentSearchResponse ToContract(this IReadOnlyList<PageMatches> pages, string query) => new(
        query,
        [.. pages.Select(p => new PageMatchesResponse(
            p.Page,
            p.Matches.Count,
            [.. p.Matches.Select(m => new TextSpanResponse(m.Start, m.Length))]))]);
}
