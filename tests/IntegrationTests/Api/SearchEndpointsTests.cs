using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Http;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>
/// Global search (SRCH-1–SRCH-5) through the API and SQL Server full-text. Every test searches
/// for a unique marker word, so documents of other tests never interfere.
/// </summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class SearchEndpointsTests : IAsyncLifetime
{
    // Full-text indexing is asynchronous; a change is usually searchable within seconds.
    private static readonly TimeSpan _indexingTimeout = TimeSpan.FromSeconds(60);

    private readonly SqlServerDatabase _database;
    private readonly ApiTestHost _host;
    private HttpClient _client = null!;

    public SearchEndpointsTests(SqlServerDatabase database)
    {
        _database = database;
        _host = new ApiTestHost(database);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _database.SkipIfUnavailable();
        _client = _host.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _host.DisposeAsync();
    }

    [Fact]
    public async Task Results_show_the_page_of_the_hit_the_match_count_and_a_highlighted_snippet()
    {
        var marker = UniqueMarker();
        var document = await _host.SaveAsync(TestDocuments.Completed(
            "Umowa najmu",
            Domain.Categories.Category.OtherId,
            TestDocuments.Now,
            "Strona tytułowa.",
            "Druga strona bez trafień.",
            $"Termin płatności czynszu: 10. dzień miesiąca. {marker} Po terminie płatności naliczane są odsetki."));

        var results = await WaitForResultsAsync($"\"termin platnosci\" {marker}");

        var result = Assert.Single(results.Items);
        Assert.Equal(document.Id, result.DocumentId);
        Assert.Equal("Umowa najmu", result.Title);
        Assert.Equal("Other", result.Category?.Name);
        Assert.Equal(3, result.Page);
        // "terminie płatności" is another word form, not the phrase "termin płatności".
        Assert.Equal(2, result.MatchCount);
        Assert.Equal([new SearchPageResponse(3, 2)], result.Pages);
        Assert.Equal(1, results.Total);
        Assert.Equal(
            ["Termin płatności", marker],
            result.Snippet.Highlights.Select(h => result.Snippet.Text.Substring(h.Start, h.Length)));
    }

    [Fact]
    public async Task Words_typed_without_diacritics_find_the_document()
    {
        var marker = UniqueMarker();
        var document = await _host.SaveAsync(TestDocuments.Completed($"Na drodze leżał żółw. {marker}"));

        var results = await WaitForResultsAsync($"zolw lezal {marker}");

        Assert.Equal(document.Id, Assert.Single(results.Items).DocumentId);
    }

    [Fact]
    public async Task A_quoted_phrase_does_not_match_words_that_are_apart()
    {
        var marker = UniqueMarker();
        await _host.SaveAsync(TestDocuments.Completed($"Termin zapłaty i warunki płatności. {marker}"));
        await WaitForResultsAsync(marker);

        var results = await SearchAsync($"\"termin płatności\" {marker}");

        Assert.Empty(results.Items);
        Assert.Equal(0, results.Total);
    }

    [Fact]
    public async Task The_category_filter_narrows_results_and_category_counts_ignore_it()
    {
        var marker = UniqueMarker();
        var first = await _host.NewCategoryAsync();
        var second = await _host.NewCategoryAsync();
        var inFirst = await _host.SaveAsync(TestDocuments.Completed("First", first.Id, TestDocuments.Now, marker));
        await _host.SaveAsync(TestDocuments.Completed("Second", second.Id, TestDocuments.Now, marker));
        await WaitForResultsAsync(marker, expected: 2);

        var results = await SearchAsync($"{marker}&categoryId={first.Id}");

        Assert.Equal(inFirst.Id, Assert.Single(results.Items).DocumentId);
        Assert.Equal(1, results.Total);
        Assert.Equal(1, results.CategoryCounts.Single(c => c.CategoryId == first.Id).Count);
        Assert.Equal(1, results.CategoryCounts.Single(c => c.CategoryId == second.Id).Count);
    }

    [Fact]
    public async Task Soft_deleted_and_unfinished_documents_are_not_searchable_and_restore_brings_hits_back()
    {
        var marker = UniqueMarker();
        var visible = await _host.SaveAsync(TestDocuments.Completed($"Widoczny {marker}"));
        var toDelete = await _host.SaveAsync(TestDocuments.Completed($"Usunięty {marker}"));
        var reprocessing = TestDocuments.Completed($"W kolejce {marker}");
        reprocessing.Reprocess();
        await _host.SaveAsync(reprocessing);
        await WaitForResultsAsync(marker, expected: 2);

        using (var deleted = await _client.DeleteAsync(new Uri($"/api/documents/{toDelete.Id}", UriKind.Relative), Cancellation))
        {
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        var afterDelete = await SearchAsync(marker);
        Assert.Equal([visible.Id], afterDelete.Items.Select(i => i.DocumentId));

        using (var restored = await _client.PostAsync(new Uri($"/api/documents/{toDelete.Id}/restore", UriKind.Relative), null, Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        }

        var afterRestore = await SearchAsync(marker);
        Assert.Equal(
            new HashSet<Guid> { visible.Id, toDelete.Id },
            afterRestore.Items.Select(i => i.DocumentId).ToHashSet());
        Assert.DoesNotContain(afterRestore.Items, i => i.DocumentId == reprocessing.Id);
    }

    [Fact]
    public async Task Results_are_paged()
    {
        var marker = UniqueMarker();
        for (var i = 0; i < 3; i++)
        {
            await _host.SaveAsync(TestDocuments.Completed($"Dokument {i} {marker}"));
        }

        await WaitForResultsAsync(marker, expected: 3);

        var secondPage = await SearchAsync($"{marker}&page=2&pageSize=2");

        Assert.Single(secondPage.Items);
        Assert.Equal(3, secondPage.Total);
        Assert.Equal(2, secondPage.Page);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?q=")]
    [InlineData("?q=%22%22")]
    public async Task A_search_without_words_is_rejected(string query)
    {
        using var response = await _client.GetAsync(new Uri("/api/search" + query, UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.Contains("q", problem?.Errors.Keys ?? []);
    }

    private static string UniqueMarker() => "m" + Guid.NewGuid().ToString("N")[..12];

    private async Task<SearchResponse> SearchAsync(string queryString)
    {
        var results = await _client.GetFromJsonAsync<SearchResponse>(
            "/api/search?q=" + Uri.EscapeDataString(queryString.Split('&')[0]) + string.Concat(queryString.Split('&').Skip(1).Select(p => "&" + p)),
            Cancellation);
        Assert.NotNull(results);
        return results;
    }

    private async Task<SearchResponse> WaitForResultsAsync(string queryString, int expected = 1)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            var results = await SearchAsync(queryString);
            if (results.Total >= expected || stopwatch.Elapsed >= _indexingTimeout)
            {
                Assert.Equal(expected, results.Total);
                return results;
            }

            await Task.Delay(500, Cancellation);
        }
    }
}
