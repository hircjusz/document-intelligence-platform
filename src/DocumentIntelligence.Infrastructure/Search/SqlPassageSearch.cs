using System.Data;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Search;

/// <summary>Passages for a question: exact search by cosine distance (ADR 0017) and SQL Server full-text (ADR 0003).</summary>
internal sealed class SqlPassageSearch(DocumentIntelligenceDbContext context) : IPassageSearch
{
    private const string VisibleDocument =
        "d.IsDeleted = 0 AND d.Status = @completed AND (@categoryId IS NULL OR d.CategoryId = @categoryId) " +
        "AND (@documentId IS NULL OR d.Id = @documentId)";

    public async Task<IReadOnlyList<Passage>> FindByMeaningAsync(
        ReadOnlyMemory<float> question, string model, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken)
    {
        var rows = await context.Database
            .SqlQueryRaw<ChunkRow>(
                $"""
                WITH nearest AS (
                    SELECT TOP (@take) c.PageId, c.Start, c.Length, VECTOR_DISTANCE('cosine', c.Embedding, @question) AS Distance
                    FROM dbo.DocumentChunks AS c
                    JOIN dbo.DocumentPages AS p ON p.Id = c.PageId
                    JOIN dbo.Documents AS d ON d.Id = p.DocumentId
                    WHERE p.EmbeddingModel = @model AND {VisibleDocument}
                    ORDER BY Distance, c.PageId, c.Start
                )
                SELECT p.Id AS PageId, p.DocumentId, d.Title, p.PageNumber, p.[Text], n.Start, n.Length
                FROM nearest AS n
                JOIN dbo.DocumentPages AS p ON p.Id = n.PageId
                JOIN dbo.Documents AS d ON d.Id = p.DocumentId
                ORDER BY n.Distance, n.PageId, n.Start
                """,
                [new SqlParameter("@question", new SqlVector<float>(question)),
                    new SqlParameter("@model", SqlDbType.NVarChar, 100) { Value = model },
                    .. CommonParameters(categoryId, documentId, take)])
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new Passage(
            new PassagePage(r.PageId, r.DocumentId, r.Title, r.PageNumber, r.Text), new TextChunk(r.Start, r.Length)))];
    }

    public async Task<IReadOnlyList<PassagePage>> FindByWordsAsync(
        string fullTextCondition, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken) =>
        await context.Database
            .SqlQueryRaw<PassagePage>(
                $"""
                SELECT TOP (@take) p.Id AS PageId, p.DocumentId, d.Title, p.PageNumber, p.[Text]
                FROM CONTAINSTABLE(dbo.DocumentPages, [Text], @condition) AS ft
                JOIN dbo.DocumentPages AS p ON p.Id = ft.[KEY]
                JOIN dbo.Documents AS d ON d.Id = p.DocumentId
                WHERE {VisibleDocument}
                ORDER BY ft.[RANK] DESC, p.Id
                """,
                [new SqlParameter("@condition", SqlDbType.NVarChar, 4000) { Value = fullTextCondition },
                    .. CommonParameters(categoryId, documentId, take)])
            .ToListAsync(cancellationToken);

    private static SqlParameter[] CommonParameters(Guid? categoryId, Guid? documentId, int take) =>
    [
        new("@completed", SqlDbType.NVarChar, 20) { Value = nameof(DocumentStatus.Completed) },
        new("@categoryId", SqlDbType.UniqueIdentifier) { Value = (object?)categoryId ?? DBNull.Value },
        new("@documentId", SqlDbType.UniqueIdentifier) { Value = (object?)documentId ?? DBNull.Value },
        new("@take", SqlDbType.Int) { Value = take },
    ];

    private sealed record ChunkRow(long PageId, Guid DocumentId, string Title, int PageNumber, string Text, int Start, int Length);
}
