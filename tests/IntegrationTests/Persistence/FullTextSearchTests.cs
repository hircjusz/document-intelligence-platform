using System.Diagnostics;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.IntegrationTests.Persistence;

/// <summary>
/// SRCH-3 and the diacritics spike from the Stage 1 plan (task 3): Polish search terms typed
/// without diacritics must find the original text, including "ł", which has no Unicode
/// decomposition.
/// </summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class FullTextSearchTests(SqlServerDatabase database)
{
    // Full-text indexing is asynchronous; a change is usually searchable within seconds.
    private static readonly TimeSpan _indexingTimeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Full_text_catalog_is_accent_insensitive_and_indexes_folded_page_text()
    {
        database.SkipIfUnavailable();
        await using var context = database.CreateContext();

        var accentSensitivity = await context.Database
            .SqlQuery<int>($"SELECT CAST(FULLTEXTCATALOGPROPERTY({FullText.CatalogName}, 'AccentSensitivity') AS int) AS Value")
            .SingleAsync(Cancellation);
        var indexedColumns = await context.Database
            .SqlQuery<string>(
                $"""
                SELECT c.name AS Value
                FROM sys.fulltext_index_columns ic
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                WHERE ic.object_id = OBJECT_ID(N'dbo.DocumentPages')
                """)
            .ToListAsync(Cancellation);

        Assert.Equal(0, accentSensitivity);
        Assert.Equal([FullText.IndexedColumn], indexedColumns);
    }

    [Theory]
    [InlineData("platnosci")]
    [InlineData("płatności")]
    [InlineData("PŁATNOŚCI")]
    [InlineData("zolw")]
    [InlineData("żółw")]
    [InlineData("\"termin platnosci\"")]
    public async Task Search_without_or_with_polish_diacritics_finds_the_page(string term)
    {
        database.SkipIfUnavailable();
        var marker = UniqueMarker();
        var document = TestDocuments.Completed(
            $"Wstęp {marker}.",
            $"Termin płatności upływa 31 grudnia. Na drodze leżał żółw. {marker}");
        await SaveAsync(document);

        var pages = await WaitForMatchAsync(document.Id, SearchCondition(term));

        Assert.Equal([2], pages);
    }

    [Fact]
    public async Task Phrase_search_does_not_match_words_that_are_apart()
    {
        database.SkipIfUnavailable();
        var marker = UniqueMarker();
        var document = TestDocuments.Completed($"Termin zapłaty i warunki płatności. {marker}");
        await SaveAsync(document);
        await WaitForMatchAsync(document.Id, SearchCondition(marker));

        var pages = await MatchingPagesAsync(document.Id, SearchCondition("\"termin płatności\""));

        Assert.Empty(pages);
    }

    /// <summary>
    /// The spike itself: what the accent-insensitive catalog does on its own, without the folded
    /// column. Accents such as ę, ś and ą are folded, but "ł" is not, because Unicode treats it as
    /// a separate letter rather than "l" with a diacritic. This is why the folded column exists
    /// (ADR 0003). If this test starts failing, SQL Server began folding "ł" and the folded column
    /// could be dropped.
    /// </summary>
    [Fact]
    public async Task Spike_accent_insensitive_catalog_alone_folds_accents_but_not_l_with_stroke()
    {
        database.SkipIfUnavailable();
        await using var context = database.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            """
            IF OBJECT_ID(N'dbo.DiacriticsSpike') IS NULL
            BEGIN
                CREATE TABLE dbo.DiacriticsSpike (Id int NOT NULL CONSTRAINT PK_DiacriticsSpike PRIMARY KEY, Body nvarchar(max) NOT NULL);
                INSERT dbo.DiacriticsSpike (Id, Body) VALUES (1, N'Zażółć gęślą jaźń. Termin płatności.');
            END
            """,
            Cancellation);
        await context.Database.ExecuteSqlRawAsync(
            $"""
            IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.DiacriticsSpike'))
                CREATE FULLTEXT INDEX ON dbo.DiacriticsSpike (Body LANGUAGE {FullText.PolishLanguage})
                    KEY INDEX PK_DiacriticsSpike ON {FullText.CatalogName}
                    WITH CHANGE_TRACKING = AUTO, STOPLIST = OFF;
            """,
            Cancellation);

        async Task<bool> RawMatchAsync(string word) => await context.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM dbo.DiacriticsSpike WHERE CONTAINS(Body, {word})")
            .SingleAsync(Cancellation) > 0;

        var stopwatch = Stopwatch.StartNew();
        while (!await RawMatchAsync("gęślą"))
        {
            Assert.True(stopwatch.Elapsed < _indexingTimeout, "The spike table was not indexed in time.");
            await Task.Delay(500, Cancellation);
        }

        Assert.True(await RawMatchAsync("gesla"), "Expected ę, ś and ą to be folded by ACCENT_SENSITIVITY = OFF.");
        Assert.True(await RawMatchAsync("płatnosci"), "Expected ś to be folded when ł is typed as is.");
        Assert.False(await RawMatchAsync("platnosci"), "SQL Server now folds ł: the folded column may be unnecessary.");
    }

    /// <summary>
    /// Builds a CONTAINS condition the way search will: the term is folded like the stored text.
    /// A quoted term stays a phrase; a bare word is quoted so punctuation cannot break the syntax.
    /// </summary>
    private static string SearchCondition(string term)
    {
        var folded = SearchTextFolding.Fold(term.Trim('"'));
        return $"\"{folded.Replace("\"", string.Empty, StringComparison.Ordinal)}\"";
    }

    private static string UniqueMarker() => "m" + Guid.NewGuid().ToString("N")[..12];

    private async Task SaveAsync(Document document)
    {
        await using var context = database.CreateContext();
        context.Documents.Add(document);
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<List<int>> MatchingPagesAsync(Guid documentId, string condition)
    {
        await using var context = database.CreateContext();
        return await context.DocumentPages
            .FromSql($"SELECT * FROM dbo.DocumentPages WHERE CONTAINS(FoldedText, {condition})")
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
}
