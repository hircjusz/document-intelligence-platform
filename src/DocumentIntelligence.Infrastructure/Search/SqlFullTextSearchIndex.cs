using System.Data;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Search;

/// <summary>
/// Global search with SQL Server full-text (ADR 0003). CONTAINSTABLE ranks matching pages; a
/// document ranks by its best page. Only Completed documents that are not soft-deleted match
/// (SRCH-1, DOC-8). The condition comes from <see cref="SearchQuery.FullTextCondition"/> and is
/// always passed as a parameter.
/// </summary>
internal sealed class SqlFullTextSearchIndex(DocumentIntelligenceDbContext context) : ISearchIndex
{
    private const string _matchingDocuments =
        """
        SELECT p.DocumentId, d.CategoryId, MAX(ft.[RANK]) AS [Rank]
        FROM CONTAINSTABLE(dbo.DocumentPages, [Text], @condition) AS ft
        JOIN dbo.DocumentPages AS p ON p.Id = ft.[KEY]
        JOIN dbo.Documents AS d ON d.Id = p.DocumentId
        WHERE d.IsDeleted = 0 AND d.Status = @completed
        GROUP BY p.DocumentId, d.CategoryId
        """;

    public async Task<SearchIndexResult> SearchAsync(
        string fullTextCondition,
        Guid? categoryId,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullTextCondition);

        var counts = await context.Database
            .SqlQueryRaw<CategoryCountRow>(
                $"""
                WITH hits AS ({_matchingDocuments})
                SELECT hits.CategoryId, c.Name, COUNT(*) AS [Count]
                FROM hits LEFT JOIN dbo.Categories AS c ON c.Id = hits.CategoryId
                GROUP BY hits.CategoryId, c.Name
                """,
                Condition(fullTextCondition),
                Completed())
            .ToListAsync(cancellationToken);

        var total = categoryId is null
            ? counts.Sum(c => c.Count)
            : counts.Where(c => c.CategoryId == categoryId).Sum(c => c.Count);

        var ranked = await context.Database
            .SqlQueryRaw<RankedDocumentRow>(
                $"""
                WITH hits AS ({_matchingDocuments})
                SELECT DocumentId, [Rank] FROM hits
                WHERE @categoryId IS NULL OR CategoryId = @categoryId
                ORDER BY [Rank] DESC, DocumentId
                OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY
                """,
                Condition(fullTextCondition),
                Completed(),
                new SqlParameter("@categoryId", SqlDbType.UniqueIdentifier) { Value = (object?)categoryId ?? DBNull.Value },
                new SqlParameter("@skip", SqlDbType.Int) { Value = skip },
                new SqlParameter("@take", SqlDbType.Int) { Value = take })
            .ToListAsync(cancellationToken);

        var ids = ranked.Select(r => r.DocumentId).ToList();
        var documents = await context.Documents
            .AsNoTracking()
            .Where(d => ids.Contains(d.Id))
            .Select(d => new
            {
                d.Id,
                d.Title,
                d.CategoryId,
                CategoryName = context.Categories.Where(c => c.Id == d.CategoryId).Select(c => c.Name).FirstOrDefault(),
            })
            .ToDictionaryAsync(d => d.Id, cancellationToken);

        var pages = (await context.DocumentPages
            .FromSql($"SELECT * FROM dbo.DocumentPages WHERE CONTAINS([Text], {fullTextCondition})")
            .AsNoTracking()
            .Where(p => ids.Contains(p.DocumentId))
            .Select(p => new { p.DocumentId, p.PageNumber, p.Text })
            .ToListAsync(cancellationToken))
            .ToLookup(p => p.DocumentId);

        // Keep the rank order; a document deleted between the queries is dropped.
        var results = ids
            .Where(documents.ContainsKey)
            .Select(id =>
            {
                var document = documents[id];
                return new SearchIndexDocument(
                    id,
                    document.Title,
                    document.CategoryId,
                    document.CategoryName,
                    [.. pages[id].OrderBy(p => p.PageNumber).Select(p => new SearchIndexPage(p.PageNumber, p.Text))]);
            })
            .ToList();

        return new SearchIndexResult(
            total,
            results,
            [.. counts.OrderBy(c => c.Name).Select(c => new SearchCategoryCount(c.CategoryId, c.Name, c.Count))]);
    }

    private static SqlParameter Condition(string fullTextCondition) =>
        new("@condition", SqlDbType.NVarChar, 4000) { Value = fullTextCondition };

    private static SqlParameter Completed() =>
        new("@completed", SqlDbType.NVarChar, 20) { Value = nameof(DocumentStatus.Completed) };

    private sealed record CategoryCountRow(Guid? CategoryId, string? Name, int Count);

    private sealed record RankedDocumentRow(Guid DocumentId, int Rank);
}
