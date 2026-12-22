using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Embeddings;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>
/// Search by meaning (SRCH-8) through the API and SQL Server, with a fake embedding service whose
/// queries all point along the first axis. Every test has its own model name, so documents of
/// other tests never interfere.
/// </summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class SemanticSearchEndpointsTests : IAsyncLifetime
{
    private readonly SqlServerDatabase _database;
    private readonly FakeEmbedder _embedder = new();
    private readonly ApiTestHost _host;
    private HttpClient _client = null!;

    public SemanticSearchEndpointsTests(SqlServerDatabase database)
    {
        _database = database;
        _host = new ApiTestHost(database) { Embedder = _embedder };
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
    public async Task Documents_are_ranked_by_their_closest_passage()
    {
        var category = await _host.NewCategoryAsync();
        var middle = await SaveAsync(Completed("Middle", category.Id, "Trochę o czynszu."), 0.5f);
        var best = await SaveAsync(Completed("Best", category.Id, "Strona tytułowa.", "Najemca płaci czynsz."), 0f, 0.9f);
        var last = await SaveAsync(Completed("Last", category.Id, "Przepis na zupę."), 0.1f);

        var results = await SearchAsync();

        Assert.Equal([best.Id, middle.Id, last.Id], results.Items.Select(i => i.DocumentId));
        Assert.Equal((3, 1, 20), (results.Total, results.Page, results.PageSize));
        var first = results.Items[0];
        Assert.Equal(("Best", category.Name, 2, 0), (first.Title, first.Category?.Name, first.Page, first.MatchCount));
        Assert.Equal([new SearchPageResponse(2, 0)], first.Pages);
        Assert.Equal("Najemca płaci czynsz.", first.Snippet.Text);
        Assert.Empty(first.Snippet.Highlights);
    }

    [Fact]
    public async Task At_most_twenty_documents_are_returned()
    {
        for (var i = 0; i < 21; i++)
        {
            await SaveAsync(TestDocuments.Completed($"Dokument {i}"), 0.5f);
        }

        Assert.Equal(20, (await SearchAsync()).Items.Count);
    }

    [Fact]
    public async Task The_category_filter_narrows_results_and_category_counts_ignore_it()
    {
        var first = await _host.NewCategoryAsync();
        var second = await _host.NewCategoryAsync();
        var inFirst = await SaveAsync(Completed("First", first.Id, "Umowa"), 0.2f);
        await SaveAsync(Completed("Second", second.Id, "Umowa"), 0.9f);
        await SaveAsync(TestDocuments.Completed("Umowa"), 0.9f);

        var results = await SearchAsync($"&categoryId={first.Id}");

        Assert.Equal(inFirst.Id, Assert.Single(results.Items).DocumentId);
        Assert.Equal(1, results.Total);
        Assert.Equal(
            new HashSet<(Guid?, string?, int)> { (first.Id, first.Name, 1), (second.Id, second.Name, 1), (null, null, 1) },
            results.CategoryCounts.Select(c => (c.CategoryId, c.Name, c.Count)).ToHashSet());
    }

    [Fact]
    public async Task Deleted_unfinished_and_not_yet_embedded_documents_are_left_out()
    {
        var visible = await SaveAsync(TestDocuments.Completed("Widoczny"), 0.5f);
        var deleted = TestDocuments.Completed("Usunięty");
        deleted.Delete(TestDocuments.Now);
        await SaveAsync(deleted, 0.9f);
        var reprocessing = TestDocuments.Completed("W kolejce");
        reprocessing.Reprocess();
        await SaveAsync(reprocessing, 0.9f);
        await SaveAsync(TestDocuments.Completed("Inny model"), "another-model", 0.9f);
        await _host.SaveAsync(TestDocuments.Completed("Jeszcze bez wektora"));

        var results = await SearchAsync();

        Assert.Equal(visible.Id, Assert.Single(results.Items).DocumentId);
        Assert.Equal(1, Assert.Single(results.CategoryCounts).Count);
    }

    [Fact]
    public async Task An_outage_is_a_503_that_names_no_engine_and_text_search_keeps_working()
    {
        _embedder.Fails = true;

        using var response = await _client.GetAsync(new Uri("/api/search?mode=meaning&q=czynsz", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Search by meaning does not answer right now. Try again later or search for exact words.", problem?.Detail);
        Assert.DoesNotContain("secret-engine", await response.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        using var exact = await _client.GetAsync(new Uri("/api/search?q=czynsz", UriKind.Relative), Cancellation);
        Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
    }

    [Fact]
    public async Task Without_an_embedding_service_the_feature_is_reported_as_off()
    {
        await using var host = new ApiTestHost(_database);
        using var client = host.CreateClient();

        Assert.Equal(new FeaturesResponse(false), await client.GetFromJsonAsync<FeaturesResponse>("/api/features", Cancellation));
        Assert.Equal(new FeaturesResponse(true), await _client.GetFromJsonAsync<FeaturesResponse>("/api/features", Cancellation));
        using var response = await client.GetAsync(new Uri("/api/search?mode=meaning&q=czynsz", UriKind.Relative), Cancellation);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData("?mode=meaning", "q")]
    [InlineData("?mode=fuzzy&q=czynsz", "mode")]
    public async Task Invalid_parameters_are_rejected(string query, string field)
    {
        using var response = await _client.GetAsync(new Uri("/api/search" + query, UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.Contains(field, problem?.Errors.Keys ?? []);
    }

    private static Document Completed(string title, Guid categoryId, params string[] pages) =>
        TestDocuments.Completed(title, categoryId, TestDocuments.Now, pages);

    private Task<Document> SaveAsync(Document document, params float[] closeness) => SaveAsync(document, _embedder.Model, closeness);

    /// <summary>Saves the document with one chunk per page, as close to every query as given (0 to 1).</summary>
    private async Task<Document> SaveAsync(Document document, string model, params float[] closeness)
    {
        await _host.SaveAsync(document);
        await using var context = _database.CreateContext();
        var pages = await context.DocumentPages.Where(p => p.DocumentId == document.Id).OrderBy(p => p.PageNumber).ToListAsync(Cancellation);
        foreach (var (page, cosine) in pages.Zip(closeness))
        {
            context.Entry(page).Property("EmbeddingModel").CurrentValue = model;
            context.DocumentChunks.Add(new DocumentChunk
            {
                PageId = page.Id,
                Number = 1,
                Start = 0,
                Length = page.Text.Length,
                Embedding = new SqlVector<float>(Vector(cosine)),
            });
        }

        await context.SaveChangesAsync(Cancellation);
        return document;
    }

    private async Task<SearchResponse> SearchAsync(string parameters = "")
    {
        var results = await _client.GetFromJsonAsync<SearchResponse>("/api/search?mode=meaning&q=kto+p%C5%82aci" + parameters, Cancellation);
        Assert.NotNull(results);
        return results;
    }

    private static float[] Vector(float cosine)
    {
        var vector = new float[1536];
        vector[0] = cosine;
        vector[1] = MathF.Sqrt(1 - (cosine * cosine));
        return vector;
    }

    private sealed class FakeEmbedder : ITextEmbedder
    {
        public string Model { get; } = "model-" + Guid.NewGuid().ToString("N");

        public bool Fails { get; set; }

        public Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken) =>
            Fails
                ? throw new HttpRequestException("secret-engine is down")
                : Task.FromResult<IReadOnlyList<ReadOnlyMemory<float>>>([.. texts.Select(_ => new ReadOnlyMemory<float>(Vector(1)))]);
    }
}
