using System.Diagnostics;
using DocumentIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.IntegrationTests.Persistence;

/// <summary>
/// SRCH-3 and the diacritics spike from the Stage 1 plan (task 3): Polish search terms typed
/// without diacritics must find the original text. The spike showed that the accent-insensitive
/// catalog folds every Polish letter, including "ł", which has no Unicode decomposition, so no
/// folded copy of the text is needed (ADR 0003). These tests guard that finding: if a SQL Server
/// version or collation change stops folding "ł", they fail.
/// </summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class FullTextSearchTests(SqlServerDatabase database)
{
    // Full-text indexing is asynchronous; a change is usually searchable within seconds.
    private static readonly TimeSpan _indexingTimeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Full_text_catalog_is_accent_insensitive_and_indexes_page_text_in_polish()
    {
        database.SkipIfUnavailable();
        await using var context = database.CreateContext();

        var accentSensitivity = await context.Database
            .SqlQuery<int>($"SELECT CAST(FULLTEXTCATALOGPROPERTY({FullText.CatalogName}, 'AccentSensitivity') AS int) AS Value")
            .SingleAsync(Cancellation);
        var indexedColumns = await context.Database
            .SqlQuery<IndexedColumn>(
                $"""
                SELECT c.name AS Name, ic.language_id AS LanguageId
                FROM sys.fulltext_index_columns ic
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                WHERE ic.object_id = OBJECT_ID(N'dbo.DocumentPages')
                """)
            .ToListAsync(Cancellation);

        Assert.Equal(0, accentSensitivity);
        Assert.Equal([new IndexedColumn(FullText.IndexedColumn, FullText.PolishLanguage)], indexedColumns);
    }

    [Theory]
    [InlineData("platnosci")]
    [InlineData("płatności")]
    [InlineData("PLATNOSCI")]
    [InlineData("PŁATNOŚCI")]
    [InlineData("zolw")]
    [InlineData("żółw")]
    [InlineData("lezal")]
    [InlineData("termin platnosci")]
    public async Task Search_with_or_without_polish_diacritics_finds_the_page(string phrase)
    {
        database.SkipIfUnavailable();
        var marker = UniqueMarker();
        var document = TestDocuments.Completed(
            $"Wstęp {marker}.",
            $"Termin płatności upływa 31 grudnia. Na drodze leżał żółw. {marker}");
        await SaveAsync(document);

        var pages = await WaitForMatchAsync(document.Id, Phrase(phrase));

        Assert.Equal([2], pages);
    }

    [Fact]
    public async Task Phrase_search_does_not_match_words_that_are_apart()
    {
        database.SkipIfUnavailable();
        var marker = UniqueMarker();
        var document = TestDocuments.Completed($"Termin zapłaty i warunki płatności. {marker}");
        await SaveAsync(document);
        await WaitForMatchAsync(document.Id, Phrase(marker));

        var pages = await MatchingPagesAsync(document.Id, Phrase("termin płatności"));

        Assert.Empty(pages);
    }

    /// <summary>A quoted CONTAINS phrase; quotes inside the phrase are removed so it cannot break the syntax.</summary>
    private static string Phrase(string text) => $"\"{text.Replace("\"", string.Empty, StringComparison.Ordinal)}\"";

    private static string UniqueMarker() => "m" + Guid.NewGuid().ToString("N")[..12];

    private async Task SaveAsync(Domain.Documents.Document document)
    {
        await using var context = database.CreateContext();
        context.Documents.Add(document);
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<List<int>> MatchingPagesAsync(Guid documentId, string condition)
    {
        await using var context = database.CreateContext();
        return await context.DocumentPages
            .FromSql($"SELECT * FROM dbo.DocumentPages WHERE CONTAINS(Text, {condition})")
            .Where(p => p.DocumentId == documentId)
            .OrderBy(p => p.PageNumber)
            .Select(p => p.PageNumber)
            .ToListAsync(Cancellation);
    }

    private async Task<List<int>> WaitForMatchAsync(Guid documentId, string condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            var pages = await MatchingPagesAsync(documentId, condition);
            if (pages.Count > 0 || stopwatch.Elapsed >= _indexingTimeout)
            {
                return pages;
            }

            await Task.Delay(500, Cancellation);
        }
    }

    private sealed record IndexedColumn(string Name, int LanguageId);
}
