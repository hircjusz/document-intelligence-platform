using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Documents;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Health;
using DocumentIntelligence.Infrastructure.Persistence.Configurations;
using DocumentIntelligence.IntegrationTests.Documents;
using DocumentIntelligence.IntegrationTests.Persistence;
using DocumentIntelligence.Worker.Ocr;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace DocumentIntelligence.IntegrationTests.Processing;

/// <summary>
/// Stage 1 task 5 "done when": documents uploaded through the API on the Compose stack are picked
/// up from the queue by the OCR worker and end with the expected status and text: a text PDF, a
/// scanned PDF and a PNG scan are Completed, a blurred scan is Failed with Unreadable.
/// </summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class OcrWorkerAgainstLocalStackTests(SqlServerDatabase database) : IAsyncLifetime
{
    private static readonly string _containerName = $"test-ocr-{Guid.NewGuid():N}"[..40];
    private static readonly TimeSpan _processingTimeout = TimeSpan.FromSeconds(120);

    private WebApplicationFactory<Program>? _api;
    private IHost? _worker;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_four_fixtures_end_with_the_expected_status_and_text()
    {
        await StartAsync();

        var textPdf = await UploadAsync(OcrFixtures.TextPdf(OcrFixtures.InvoiceLines, ["Strona druga: warunki dostawy"]), "faktura.pdf");
        var scannedPdf = await UploadAsync(OcrFixtures.ScannedPdf(OcrFixtures.InvoiceLines), "skan.pdf");
        var png = await UploadAsync(OcrFixtures.Png(OcrFixtures.InvoiceLines), "skan.png");
        var blurred = await UploadAsync(OcrFixtures.BlurredPng(OcrFixtures.InvoiceLines), "rozmazany.png");

        var text = await WaitUntilFinishedAsync(textPdf);
        Assert.Equal(DocumentStatus.Completed, text.Status);
        Assert.Equal([1, 2], text.Pages.Select(p => p.PageNumber));
        Assert.Contains("Zażółć gęślą jaźń", text.Pages[0].Text, StringComparison.Ordinal);
        Assert.Contains("warunki dostawy", text.Pages[1].Text, StringComparison.Ordinal);

        // Keyword categorisation after extraction (PRC-8): all four Invoices keywords occur, and
        // "Strona" on page 2 matches the Contracts keyword "strony": 0.9375 × 4 of 5 occurrences.
        Assert.Equal(CategorySeed.InvoicesId, text.CategoryId);
        Assert.Equal(CategorySource.Automatic, text.CategorySource);
        Assert.Equal(0.75, text.CategoryConfidence);

        var scanned = await WaitUntilFinishedAsync(scannedPdf);
        Assert.Equal(DocumentStatus.Completed, scanned.Status);
        Assert.Contains("płatności", Assert.Single(scanned.Pages).Text, StringComparison.Ordinal);
        Assert.Equal(CategorySeed.InvoicesId, scanned.CategoryId);

        var image = await WaitUntilFinishedAsync(png);
        Assert.Equal(DocumentStatus.Completed, image.Status);
        Assert.Contains("Spółka", Assert.Single(image.Pages).Text, StringComparison.Ordinal);

        var unreadable = await WaitUntilFinishedAsync(blurred);
        Assert.Equal(DocumentStatus.Failed, unreadable.Status);
        Assert.Equal(FailureReason.Unreadable, unreadable.FailureReason);
        Assert.Empty(unreadable.Pages);
        Assert.Null(unreadable.CategoryId);

        // The status endpoint shows the result to clients (PRC-2).
        using var client = _api!.CreateClient();
        var status = await client.GetFromJsonAsync<Dictionary<string, object>>($"/api/documents/{textPdf}/status", Cancellation);
        Assert.Equal("Completed", status!["status"].ToString());
    }

    [Fact]
    public async Task The_worker_is_ready_once_it_receives_from_the_queue()
    {
        await StartAsync();
        var health = _worker!.Services.GetRequiredService<HealthCheckService>();

        // The consumer starts receiving shortly after the host has started.
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
        HealthReport report;
        while ((report = await health.CheckHealthAsync(Cancellation)).Status != HealthStatus.Healthy && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(250, Cancellation);
        }

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Equal(
            [HealthCheckNames.BlobStorage, HealthCheckNames.Database, HealthCheckNames.ProcessingQueue],
            report.Entries.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_repeated_message_and_processing_again_leave_exactly_one_set_of_pages()
    {
        await StartAsync();
        var id = await UploadAsync(OcrFixtures.TextPdf(OcrFixtures.InvoiceLines), "faktura.pdf");
        var first = await WaitUntilFinishedAsync(id);
        Assert.Equal(DocumentStatus.Completed, first.Status);

        // The same request delivered again (PRC-5).
        var scope = _worker!.Services.CreateAsyncScope();
        await using (scope)
        {
            var outcome = await scope.ServiceProvider.GetRequiredService<ProcessDocumentHandler>()
                .HandleAsync(new ProcessDocument(id, Guid.NewGuid(), DateTimeOffset.UtcNow), Cancellation);
            Assert.Equal(ProcessingResult.AlreadyProcessed, outcome.Result);
        }

        var afterRepeat = await LoadAsync(id);
        Assert.Equal(first.ProcessedAt, afterRepeat.ProcessedAt);
        Assert.Equal(1, await CountPagesAsync(id));

        // "Process again" (PRC-7) replaces the pages.
        using var client = _api!.CreateClient();
        using var response = await client.PostAsync(new Uri($"/api/documents/{id}/reprocess", UriKind.Relative), null, Cancellation);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var again = await WaitUntilFinishedAsync(id, after: first.ProcessedAt);
        Assert.Equal(DocumentStatus.Completed, again.Status);
        Assert.Equal(1, await CountPagesAsync(id));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_worker is not null)
        {
            await _worker.StopAsync(CancellationToken.None);
            _worker.Dispose();
        }

        if (_api is not null)
        {
            await _api.DisposeAsync();
        }
    }

    private async Task StartAsync()
    {
        database.SkipIfUnavailable();
        LocalStack.SkipIfUnavailable();
        OcrTools.SkipIfUnavailable();

        _api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DocumentIntelligence", database.ConnectionString);
            builder.UseSetting("Storage:Blob:ConnectionString", LocalStack.Blob);
            builder.UseSetting("Storage:Blob:ContainerName", _containerName);
            builder.UseSetting("Messaging:ServiceBus:ConnectionString", LocalStack.ServiceBus);
            builder.UseSetting("Outbox:PollInterval", "00:00:01");
        });

        var worker = Host.CreateApplicationBuilder();
        worker.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DocumentIntelligence"] = database.ConnectionString,
            ["Storage:Blob:ConnectionString"] = LocalStack.Blob,
            ["Storage:Blob:ContainerName"] = _containerName,
            ["Messaging:ServiceBus:ConnectionString"] = LocalStack.ServiceBus,
            ["Messaging:Consumer:RetryBaseDelay"] = "00:00:00.200",
        });
        worker.Services.AddOcrWorker(worker.Configuration);
        _worker = worker.Build();
        await _worker.StartAsync(Cancellation);
    }

    private async Task<Guid> UploadAsync(byte[] file, string fileName)
    {
        using var client = _api!.CreateClient();
        using var form = TestFiles.Form(file, fileName, title: Path.GetFileNameWithoutExtension(fileName), language: "pl");
        using var response = await client.PostAsync(new Uri("/api/documents", UriKind.Relative), form, Cancellation);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<UploadDocumentResponse>(Cancellation))!.DocumentId;
    }

    private async Task<Document> WaitUntilFinishedAsync(Guid id, DateTimeOffset? after = null)
    {
        var deadline = DateTimeOffset.UtcNow + _processingTimeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            var document = await LoadAsync(id);
            if (document.Status is DocumentStatus.Completed or DocumentStatus.Failed && (after is null || document.ProcessedAt > after))
            {
                return document;
            }

            await Task.Delay(500, Cancellation);
        }

        Assert.Fail($"Document {id} did not finish processing within {_processingTimeout}.");
        return null!;
    }

    private async Task<Document> LoadAsync(Guid id)
    {
        await using var context = database.CreateContext();
        return await context.Documents.AsNoTracking().Include(d => d.Pages.OrderBy(p => p.PageNumber)).SingleAsync(d => d.Id == id, Cancellation);
    }

    private async Task<int> CountPagesAsync(Guid id)
    {
        await using var context = database.CreateContext();
        return await context.Set<DocumentPage>().CountAsync(p => p.DocumentId == id, Cancellation);
    }
}
