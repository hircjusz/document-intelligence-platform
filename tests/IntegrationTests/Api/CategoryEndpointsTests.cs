using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Http;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>Categories screen endpoints (CAT-1–CAT-4) against SQL Server.</summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class CategoryEndpointsTests : IAsyncLifetime
{
    private readonly SqlServerDatabase _database;
    private readonly ApiTestHost _host;
    private HttpClient _client = null!;

    public CategoryEndpointsTests(SqlServerDatabase database)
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
    public async Task List_shows_seeded_categories_with_keywords_and_document_counts()
    {
        var category = await _host.NewCategoryAsync();
        await _host.SaveAsync(TestDocuments.Completed("One", category.Id, TestDocuments.Now, "x"));
        var deleted = TestDocuments.Completed("Deleted", category.Id, TestDocuments.Now, "x");
        deleted.Delete(TestDocuments.Now);
        await _host.SaveAsync(deleted);

        var categories = await ListAsync();

        Assert.Contains(categories, c => c.Name == "Invoices" && c.Keywords.Contains("faktura") && !c.IsBuiltIn);
        Assert.Contains(categories, c => c.Id == Category.OtherId && c.IsBuiltIn);
        Assert.Equal(1, categories.Single(c => c.Id == category.Id).DocumentCount);
    }

    [Fact]
    public async Task Create_returns_the_category_and_a_location()
    {
        var name = "Receipts " + Guid.NewGuid().ToString("N")[..6];

        using var response = await _client.PostAsJsonAsync("/api/categories", new { name, keywords = new[] { "paragon", "NIP" } }, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CategoryResponse>(Cancellation);
        Assert.NotNull(created);
        Assert.Equal(name, created.Name);
        Assert.Equal(["paragon", "NIP"], created.Keywords);
        Assert.Equal($"/api/categories/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Contains(await ListAsync(), c => c.Id == created.Id);
    }

    [Fact]
    public async Task A_duplicate_name_in_other_casing_is_rejected_inline()
    {
        using var response = await _client.PostAsJsonAsync("/api/categories", new { name = "INVOICES" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.Contains("name", problem?.Errors.Keys ?? []);
    }

    [Fact]
    public async Task Update_changes_name_and_keywords()
    {
        var category = await _host.NewCategoryAsync();
        var name = category.Name + " renamed";

        using var response = await _client.PutAsJsonAsync($"/api/categories/{category.Id}", new { name, keywords = new[] { "nowe" } }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<CategoryResponse>(Cancellation);
        Assert.Equal(name, updated?.Name);
        Assert.Equal(["nowe"], updated?.Keywords);
    }

    [Fact]
    public async Task Delete_moves_documents_including_deleted_ones_to_other()
    {
        var category = await _host.NewCategoryAsync();
        var document = await _host.SaveAsync(TestDocuments.Completed("Moved", category.Id, TestDocuments.Now, "x"));
        var deleted = TestDocuments.Completed("Moved while deleted", category.Id, TestDocuments.Now, "x");
        deleted.Delete(TestDocuments.Now);
        await _host.SaveAsync(deleted);
        var otherBefore = (await ListAsync()).Single(c => c.Id == Category.OtherId).DocumentCount;

        using var response = await _client.DeleteAsync(new Uri($"/api/categories/{category.Id}", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var categories = await ListAsync();
        Assert.DoesNotContain(categories, c => c.Id == category.Id);
        Assert.Equal(otherBefore + 1, categories.Single(c => c.Id == Category.OtherId).DocumentCount);
        var details = await _client.GetFromJsonAsync<DocumentDetailsResponse>($"/api/documents/{document.Id}", Cancellation);
        Assert.Equal(Category.OtherId, details?.Category?.Id);
    }

    [Fact]
    public async Task Other_cannot_be_deleted()
    {
        using var response = await _client.DeleteAsync(new Uri($"/api/categories/{Category.OtherId}", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(await ListAsync(), c => c.Id == Category.OtherId);
    }

    [Fact]
    public async Task Unknown_categories_are_not_found()
    {
        using var get = await _client.GetAsync(new Uri($"/api/categories/{Guid.NewGuid()}", UriKind.Relative), Cancellation);
        using var put = await _client.PutAsJsonAsync($"/api/categories/{Guid.NewGuid()}", new { name = "x" }, Cancellation);
        using var delete = await _client.DeleteAsync(new Uri($"/api/categories/{Guid.NewGuid()}", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    private async Task<List<CategoryResponse>> ListAsync()
    {
        var categories = await _client.GetFromJsonAsync<List<CategoryResponse>>("/api/categories", Cancellation);
        Assert.NotNull(categories);
        return categories;
    }
}
