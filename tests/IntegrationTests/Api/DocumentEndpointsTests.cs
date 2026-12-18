using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>Read and manage endpoints for documents (Stage 1 task 7) against SQL Server.</summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class DocumentEndpointsTests : IAsyncLifetime
{
    private readonly SqlServerDatabase _database;
    private readonly ApiTestHost _host;
    private HttpClient _client = null!;

    public DocumentEndpointsTests(SqlServerDatabase database)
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
    public async Task List_filters_by_category_and_status_sorts_pages_and_counts()
    {
        var category = await _host.NewCategoryAsync();
        var day = TestDocuments.Now;
        await _host.SaveAsync(TestDocuments.Completed("Bravo", category.Id, day.AddDays(1), "b"));
        await _host.SaveAsync(TestDocuments.Completed("Alpha", category.Id, day.AddDays(2), "a"));
        await _host.SaveAsync(TestDocuments.Completed("Charlie", category.Id, day.AddDays(3), "c1", "c2"));
        var deleted = TestDocuments.Completed("Deleted", category.Id, day.AddDays(4), "d");
        deleted.Delete(day);
        await _host.SaveAsync(deleted);

        var newestFirst = await GetListAsync($"?categoryId={category.Id}");
        Assert.Equal(["Charlie", "Alpha", "Bravo"], newestFirst.Items.Select(i => i.Title));
        Assert.Equal(3, newestFirst.Total);
        var charlie = newestFirst.Items[0];
        Assert.Equal("Completed", charlie.Status);
        Assert.Equal(2, charlie.PageCount);
        Assert.Equal(new CategoryRef(category.Id, category.Name), charlie.Category);

        var byTitle = await GetListAsync($"?categoryId={category.Id}&sort=title&page=2&pageSize=2");
        Assert.Equal(["Charlie"], byTitle.Items.Select(i => i.Title));
        Assert.Equal(3, byTitle.Total);
        Assert.Equal(2, byTitle.Page);

        var failedOnly = await GetListAsync($"?categoryId={category.Id}&status=failed");
        Assert.Empty(failedOnly.Items);
        Assert.Equal(0, failedOnly.Total);

        await AssertCountsMatchDatabaseAsync(newestFirst.Counts);
        Assert.Equal(3, newestFirst.Counts.Categories.Single(c => c.CategoryId == category.Id).Count);
    }

    [Fact]
    public async Task Processing_filter_includes_queued_documents()
    {
        var queued = await _host.SaveAsync(TestDocuments.Queued("Waiting"));

        var list = await GetListAsync("?status=processing&pageSize=100");

        Assert.Contains(list.Items, i => i.Id == queued.Id && i.Status == "Queued");
        Assert.All(list.Items, i => Assert.Contains(i.Status, new[] { "Queued", "Processing" }));
    }

    [Theory]
    [InlineData("?status=done")]
    [InlineData("?sort=size")]
    [InlineData("?direction=up")]
    [InlineData("?page=0")]
    [InlineData("?pageSize=500")]
    public async Task List_rejects_invalid_parameters_with_problem_details(string query)
    {
        using var response = await _client.GetAsync(new Uri("/api/documents" + query, UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.NotNull(problem);
        Assert.NotEmpty(problem.Errors);
    }

    [Fact]
    public async Task Details_show_metadata_and_the_automatic_category()
    {
        var document = await _host.SaveAsync(TestDocuments.Completed("Faktura 1/2026", Category.OtherId, TestDocuments.Now, "one", "two"));

        var details = await _client.GetFromJsonAsync<DocumentDetailsResponse>($"/api/documents/{document.Id}", Cancellation);

        Assert.NotNull(details);
        Assert.Equal("Faktura 1/2026", details.Title);
        Assert.Equal("Completed", details.Status);
        Assert.Null(details.Failure);
        Assert.Equal(new DocumentCategoryResponse(Category.OtherId, "Other", "auto", 0.8), details.Category);
        Assert.Equal("pl", details.Language);
        Assert.Equal(["test"], details.Tags);
        Assert.Equal("test.pdf", details.OriginalFileName);
        Assert.Equal("application/pdf", details.ContentType);
        Assert.Equal(2048, details.SizeBytes);
        Assert.Equal(2, details.PageCount);
        Assert.Equal("integration-test", details.UploadedBy);
    }

    [Fact]
    public async Task A_failed_document_shows_a_neutral_reason_with_advice()
    {
        var document = await _host.SaveAsync(TestDocuments.Failed("Blurry scan", FailureReason.Unreadable));

        var status = await _client.GetFromJsonAsync<DocumentStatusResponse>($"/api/documents/{document.Id}/status", Cancellation);

        Assert.NotNull(status);
        Assert.Equal("Failed", status.Status);
        Assert.NotNull(status.Failure);
        Assert.Equal("Unreadable", status.Failure.Code);
        Assert.Contains("300 DPI", status.Failure.Advice, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/status")]
    [InlineData("/text")]
    [InlineData("/search?q=x")]
    [InlineData("/content")]
    public async Task Unknown_documents_are_not_found(string suffix)
    {
        using var response = await _client.GetAsync(new Uri($"/api/documents/{Guid.NewGuid()}{suffix}", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Text_returns_every_page_in_order()
    {
        var document = await _host.SaveAsync(TestDocuments.Completed("Pierwsza", "Druga", "Trzecia"));

        var pages = await _client.GetFromJsonAsync<List<PageTextResponse>>($"/api/documents/{document.Id}/text", Cancellation);

        Assert.Equal(
            [new PageTextResponse(1, "Pierwsza"), new PageTextResponse(2, "Druga"), new PageTextResponse(3, "Trzecia")],
            pages);
    }

    [Fact]
    public async Task Search_in_a_document_returns_pages_and_offsets_for_highlighting()
    {
        const string page2 = "Termin płatności: 14 dni. Po terminie płatności naliczane są odsetki.";
        var document = await _host.SaveAsync(TestDocuments.Completed("Wstęp", page2));

        var result = await _client.GetFromJsonAsync<DocumentSearchResponse>(
            $"/api/documents/{document.Id}/search?q=platnosci", Cancellation);

        Assert.NotNull(result);
        var page = Assert.Single(result.Pages);
        Assert.Equal(2, page.Page);
        Assert.Equal(2, page.MatchCount);
        Assert.All(page.Matches, m => Assert.Equal("płatności", page2.Substring(m.Start, m.Length)));
    }

    [Fact]
    public async Task Content_streams_the_original_with_its_type_and_file_name()
    {
        var document = await _host.SaveAsync(TestDocuments.Completed("Plik", "x"));
        byte[] bytes = [0x25, 0x50, 0x44, 0x46, 0x2D];
        _host.Files.Put(document.Id, bytes);

        using var response = await _client.GetAsync(new Uri($"/api/documents/{document.Id}/content", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("test.pdf", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal(bytes, await response.Content.ReadAsByteArrayAsync(Cancellation));
    }

    [Fact]
    public async Task Patch_changes_title_tags_and_category_chosen_by_the_user()
    {
        var category = await _host.NewCategoryAsync();
        var document = await _host.SaveAsync(TestDocuments.Completed("Old", Category.OtherId, TestDocuments.Now, "x"));

        using var response = await _client.PatchAsJsonAsync(
            $"/api/documents/{document.Id}",
            new { title = "  New title ", categoryId = category.Id, tags = new[] { "a", "A", "b" } },
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.Content.ReadFromJsonAsync<DocumentDetailsResponse>(Cancellation);
        Assert.NotNull(details);
        Assert.Equal("New title", details.Title);
        Assert.Equal(["a", "b"], details.Tags);
        Assert.Equal(new DocumentCategoryResponse(category.Id, category.Name, "user", null), details.Category);
    }

    [Fact]
    public async Task Patch_leaves_absent_properties_unchanged()
    {
        var document = await _host.SaveAsync(TestDocuments.Completed("Keep me", Category.OtherId, TestDocuments.Now, "x"));

        using var response = await _client.PatchAsJsonAsync($"/api/documents/{document.Id}", new { tags = new[] { "only-tags" } }, Cancellation);

        var details = await response.Content.ReadFromJsonAsync<DocumentDetailsResponse>(Cancellation);
        Assert.NotNull(details);
        Assert.Equal("Keep me", details.Title);
        Assert.Equal(["only-tags"], details.Tags);
        Assert.Equal("auto", details.Category?.Source);
    }

    [Fact]
    public async Task Patch_rejects_an_empty_title_and_an_unknown_category()
    {
        var document = await _host.SaveAsync(TestDocuments.Completed("Valid", "x"));

        using var response = await _client.PatchAsJsonAsync(
            $"/api/documents/{document.Id}",
            new { title = " ", categoryId = Guid.NewGuid() },
            Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.NotNull(problem);
        Assert.Contains("title", problem.Errors.Keys);
        Assert.Contains("categoryId", problem.Errors.Keys);
    }

    [Fact]
    public async Task Reprocess_queues_a_completed_document_and_requests_processing()
    {
        var document = await _host.SaveAsync(TestDocuments.Completed("Again", "x"));

        using var response = await _client.PostAsync(new Uri($"/api/documents/{document.Id}/reprocess", UriKind.Relative), null, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Contains(document.Id, _host.ProcessingRequests.Requested);
        var status = await _client.GetFromJsonAsync<DocumentStatusResponse>($"/api/documents/{document.Id}/status", Cancellation);
        Assert.Equal("Queued", status?.Status);
    }

    [Fact]
    public async Task Reprocess_of_a_document_that_is_still_queued_is_a_conflict()
    {
        var document = await _host.SaveAsync(TestDocuments.Queued());

        using var response = await _client.PostAsync(new Uri($"/api/documents/{document.Id}/reprocess", UriKind.Relative), null, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(document.Id, _host.ProcessingRequests.Requested);
    }

    [Fact]
    public async Task Delete_hides_the_document_and_restore_brings_it_back_with_its_text()
    {
        // Title "Test document"; pages "Undo me" and "tekst strony".
        var document = await _host.SaveAsync(TestDocuments.Completed("Undo me", "tekst strony"));

        using (var deleted = await _client.DeleteAsync(new Uri($"/api/documents/{document.Id}", UriKind.Relative), Cancellation))
        {
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        using (var deletedAgain = await _client.DeleteAsync(new Uri($"/api/documents/{document.Id}", UriKind.Relative), Cancellation))
        {
            Assert.Equal(HttpStatusCode.NoContent, deletedAgain.StatusCode);
        }

        using (var hidden = await _client.GetAsync(new Uri($"/api/documents/{document.Id}", UriKind.Relative), Cancellation))
        {
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        }

        var list = await GetListAsync("?status=completed&pageSize=100");
        Assert.DoesNotContain(list.Items, i => i.Id == document.Id);

        using var restored = await _client.PostAsync(new Uri($"/api/documents/{document.Id}/restore", UriKind.Relative), null, Cancellation);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        var pages = await _client.GetFromJsonAsync<List<PageTextResponse>>($"/api/documents/{document.Id}/text", Cancellation);
        Assert.Equal([new PageTextResponse(1, "Undo me"), new PageTextResponse(2, "tekst strony")], pages);
    }

    [Fact]
    public async Task Analysis_is_reserved_for_a_later_stage()
    {
        using var response = await _client.GetAsync(new Uri($"/api/documents/{Guid.NewGuid()}/analysis", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    private async Task<DocumentListResponse> GetListAsync(string query)
    {
        var list = await _client.GetFromJsonAsync<DocumentListResponse>("/api/documents" + query, Cancellation);
        Assert.NotNull(list);
        return list;
    }

    private async Task AssertCountsMatchDatabaseAsync(DocumentCountsResponse counts)
    {
        await using var context = _database.CreateContext();
        var statuses = await context.Documents.Select(d => d.Status).ToListAsync(Cancellation);

        Assert.Equal(
            new StatusCountsResponse(
                statuses.Count,
                statuses.Count(s => s == DocumentStatus.Completed),
                statuses.Count(s => s is DocumentStatus.Queued or DocumentStatus.Processing),
                statuses.Count(s => s == DocumentStatus.Failed)),
            counts.Status);
    }
}
