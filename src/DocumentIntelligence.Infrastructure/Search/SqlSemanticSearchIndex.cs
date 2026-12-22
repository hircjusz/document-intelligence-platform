using System.Data;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.Infrastructure.Persistence.Configurations;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Search;

/// <summary>
/// Exact search by cosine distance over all stored vectors (ADR 0017); a document ranks by its
/// closest chunk.
/// </summary>
internal sealed class SqlSemanticSearchIndex(DocumentIntelligenceDbContext context) : ISemanticSearchIndex
{
    public async Task<SemanticIndexResult> SearchAsync(
        ReadOnlyMemory<float> query,
        string model,
        Guid? categoryId,
        int take,
        CancellationToken cancellationToken)
    {
        var nearest = await context.Database
            .SqlQueryRaw<ChunkRow>(
                """
                WITH chunks AS (
                    SELECT p.DocumentId, c.PageId, c.Start, c.Length, VECTOR_DISTANCE('cosine', c.Embedding, @query) AS Distance
                    FROM dbo.DocumentChunks AS c
                    JOIN dbo.DocumentPages AS p ON p.Id = c.PageId
                    JOIN dbo.Documents AS d ON d.Id = p.DocumentId
                    WHERE d.IsDeleted = 0 AND d.Status = @completed AND p.EmbeddingModel = @model
                        AND (@categoryId IS NULL OR d.CategoryId = @categoryId)
                ),
                ranked AS (
                    SELECT *, ROW_NUMBER() OVER (PARTITION BY DocumentId ORDER BY Distance, PageId, Start) AS Position
                    FROM chunks
                )
                SELECT DocumentId, PageId, Start, Length
                FROM ranked
                WHERE Position = 1
                ORDER BY Distance, DocumentId
                OFFSET 0 ROWS FETCH NEXT @take ROWS ONLY
                """,
                new SqlParameter("@query", new SqlVector<float>(query)),
                new SqlParameter("@completed", SqlDbType.NVarChar, 20) { Value = nameof(DocumentStatus.Completed) },
                new SqlParameter("@model", SqlDbType.NVarChar, 100) { Value = model },
                new SqlParameter("@categoryId", SqlDbType.UniqueIdentifier) { Value = (object?)categoryId ?? DBNull.Value },
                new SqlParameter("@take", SqlDbType.Int) { Value = take })
            .ToListAsync(cancellationToken);

        var pageIds = nearest.Select(c => c.PageId).ToList();
        var pages = await (
            from page in context.DocumentPages
            where pageIds.Contains(page.Id)
            join document in context.Documents on page.DocumentId equals document.Id
            select new
            {
                page.Id,
                page.PageNumber,
                page.Text,
                document.Title,
                document.CategoryId,
                CategoryName = context.Categories.Where(c => c.Id == document.CategoryId).Select(c => c.Name).FirstOrDefault(),
            })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var counts = await (
            from document in context.Documents
            where document.Status == DocumentStatus.Completed
                && document.Pages.Any(p =>
                    EF.Property<string?>(p, DocumentPageConfiguration.EmbeddingModelProperty) == model
                    && context.DocumentChunks.Any(c => c.PageId == p.Id))
            join category in context.Categories on document.CategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            group document by new { document.CategoryId, category.Name } into grouped
            select new { grouped.Key.CategoryId, grouped.Key.Name, Count = grouped.Count() })
            .ToListAsync(cancellationToken);

        // Keep the rank order; a page deleted or replaced between the queries is dropped.
        return new SemanticIndexResult(
            [.. nearest.Where(c => pages.ContainsKey(c.PageId)).Select(c =>
            {
                var page = pages[c.PageId];
                return new SemanticIndexDocument(
                    c.DocumentId, page.Title, page.CategoryId, page.CategoryName, page.PageNumber, page.Text, new TextChunk(c.Start, c.Length));
            })],
            [.. counts.OrderBy(c => c.Name).Select(c => new SearchCategoryCount(c.CategoryId, c.Name, c.Count))]);
    }

    private sealed record ChunkRow(Guid DocumentId, long PageId, int Start, int Length);
}
