using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DocumentIntelligence.Api.Documents;
using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.UnitTests.Application.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentIntelligence.IntegrationTests.Documents;

/// <summary>
/// The HTTP contract of <c>POST /api/documents</c> with in-memory adapters: status codes, problem
/// details and the multipart handling. The Compose stack is covered by <see cref="UploadAgainstLocalStackTests"/>.
/// </summary>
public sealed class UploadEndpointTests : IClassFixture<UploadEndpointTests.Factory>
{
    private const long MaxFileSize = 4096;

    private readonly Factory _factory;

    public UploadEndpointTests(Factory factory)
    {
        _factory = factory;
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_pdf_is_accepted_and_queued()
    {
        using var client = _factory.CreateClient();
        using var form = TestFiles.Form(TestFiles.Pdf(), language: "en", tags: ["a", "b"]);

        using var response = await client.PostAsync(Uri, form, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<UploadDocumentResponse>(Cancellation);
        Assert.NotNull(body);
        Assert.Equal("Queued", body.Status);
        Assert.Equal($"/api/documents/{body.DocumentId}/status", response.Headers.Location?.OriginalString);

        var document = _factory.Fakes.Documents[body.DocumentId];
        Assert.Equal("Invoice 12/2026", document.Title);
        Assert.Equal(["a", "b"], document.Tags);
        Assert.Contains(body.DocumentId, _factory.Fakes.ProcessingRequests);
    }

    [Fact]
    public async Task The_response_uses_camel_case_property_names()
    {
        using var client = _factory.CreateClient();
        using var form = TestFiles.Form(TestFiles.Pdf());

        using var response = await client.PostAsync(Uri, form, Cancellation);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancellation));
        Assert.True(json.RootElement.TryGetProperty("documentId", out _));
        Assert.Equal("Queued", json.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_renamed_executable_gets_415_with_a_neutral_problem()
    {
        using var client = _factory.CreateClient();
        using var form = TestFiles.Form(TestFiles.Executable(), fileName: "invoice.pdf");

        using var response = await client.PostAsync(Uri, form, Cancellation);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("Upload a PDF, PNG, JPG or TIFF file.", problem?.Detail);
    }

    [Fact]
    public async Task A_missing_title_gets_400_with_the_field_error()
    {
        using var client = _factory.CreateClient();
        using var form = TestFiles.Form(TestFiles.Pdf(), title: null);

        using var response = await client.PostAsync(Uri, form, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancellation);
        Assert.Contains("title", problem!.Errors.Keys);
    }

    [Fact]
    public async Task A_missing_file_gets_400()
    {
        using var client = _factory.CreateClient();
        using var form = TestFiles.Form(file: null);

        using var response = await client.PostAsync(Uri, form, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancellation);
        Assert.Contains("file", problem!.Errors.Keys);
    }

    [Fact]
    public async Task A_file_over_the_limit_gets_413()
    {
        using var client = _factory.CreateClient();
        using var form = TestFiles.Form(TestFiles.Pdf(minimumLength: (int)MaxFileSize + 1));

        using var response = await client.PostAsync(Uri, form, Cancellation);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_json_body_gets_415()
    {
        using var client = _factory.CreateClient();
        using var content = JsonContent.Create(new { title = "x" });

        using var response = await client.PostAsync(Uri, content, Cancellation);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task A_repeated_idempotency_key_returns_the_first_document()
    {
        using var client = _factory.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await PostWithKeyAsync(client, key);
        var second = await PostWithKeyAsync(client, key);

        Assert.Equal(HttpStatusCode.Accepted, first.Status);
        Assert.Equal(HttpStatusCode.Accepted, second.Status);
        Assert.Equal(first.Body.DocumentId, second.Body.DocumentId);
        Assert.False(first.Replayed);
        Assert.True(second.Replayed);
    }

    [Fact]
    public async Task The_openapi_document_describes_the_upload_form()
    {
        using var client = _factory.CreateClient();

        using var json = JsonDocument.Parse(await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Cancellation));

        var operation = json.RootElement.GetProperty("paths").GetProperty("/api/documents").GetProperty("post");
        Assert.Equal("UploadDocument", operation.GetProperty("operationId").GetString());
        var schema = operation.GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        var properties = schema.GetProperty("properties");
        Assert.Equal("binary", properties.GetProperty("file").GetProperty("format").GetString());
        Assert.True(properties.TryGetProperty("title", out _));
        Assert.True(operation.GetProperty("responses").TryGetProperty("202", out _));
        Assert.Contains(
            operation.GetProperty("parameters").EnumerateArray(),
            p => p.GetProperty("name").GetString() == "Idempotency-Key");
    }

    private static Uri Uri => new("/api/documents", UriKind.Relative);

    private static async Task<(HttpStatusCode Status, UploadDocumentResponse Body, bool Replayed)> PostWithKeyAsync(HttpClient client, string key)
    {
        using var form = TestFiles.Form(TestFiles.Pdf());
        using var request = new HttpRequestMessage(HttpMethod.Post, Uri) { Content = form };
        request.Headers.Add("Idempotency-Key", key);

        using var response = await client.SendAsync(request, Cancellation);
        var body = await response.Content.ReadFromJsonAsync<UploadDocumentResponse>(Cancellation);
        var replayed = response.Headers.TryGetValues("Idempotent-Replayed", out var values) && values.Contains("true");
        return (response.StatusCode, body!, replayed);
    }

    /// <summary>The real API host with the upload ports replaced by <see cref="UploadFakes"/>.</summary>
    public sealed class Factory : WebApplicationFactory<Program>
    {
        public UploadFakes Fakes { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Outbox:Enabled", "false");
            builder.UseSetting("Uploads:MaxFileSizeBytes", MaxFileSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDocumentFileStore>(Fakes);
                services.AddSingleton<IDocumentRepository>(Fakes);
                services.AddSingleton<ICategoryRepository>(Fakes);
                services.AddSingleton<IUploadIdempotency>(Fakes);
                services.AddSingleton<IProcessingRequests>(Fakes);
                services.AddSingleton<IUnitOfWork>(Fakes);
            });
        }
    }
}
