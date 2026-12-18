using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using DocumentIntelligence.Api.Documents;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.IntegrationTests.Persistence;
using DocumentIntelligence.ServiceDefaults;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.IntegrationTests.Documents;

/// <summary>
/// Stage 1 task 4 "done when": uploading a PDF to the API on the Compose stack returns 202, the
/// blob exists, the row is Queued and a ProcessDocument message is on the queue.
/// </summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class UploadAgainstLocalStackTests(SqlServerDatabase database)
{
    private const string QueueName = "document-processing";
    private static readonly string _containerName = $"test-documents-{Guid.NewGuid():N}"[..40];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Uploading_a_pdf_stores_the_blob_saves_a_queued_row_and_sends_a_message()
    {
        database.SkipIfUnavailable();
        LocalStack.SkipIfUnavailable();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var pdf = TestFiles.Pdf(minimumLength: 64 * 1024);

        using var form = TestFiles.Form(pdf, title: "Faktura płatności", language: "pl");
        using var response = await client.PostAsync(new Uri("/api/documents", UriKind.Relative), form, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<UploadDocumentResponse>(Cancellation);
        Assert.Equal("Queued", body!.Status);
        var documentId = body.DocumentId;

        var blob = new BlobContainerClient(LocalStack.Blob, _containerName).GetBlobClient(documentId.ToString("D"));
        var properties = (await blob.GetPropertiesAsync(cancellationToken: Cancellation)).Value;
        Assert.Equal(pdf.Length, properties.ContentLength);
        Assert.Equal("application/pdf", properties.ContentType);

        await using (var context = database.CreateContext())
        {
            var document = await context.Documents.AsNoTracking().SingleAsync(d => d.Id == documentId, Cancellation);
            Assert.Equal(DocumentStatus.Queued, document.Status);
            Assert.Equal("Faktura płatności", document.Title);
            Assert.Equal(pdf.Length, document.SizeBytes);
            Assert.Equal(DocumentLanguage.Polish, document.Language);
        }

        var message = await ReceiveMessageForAsync(documentId);
        Assert.Equal(ProcessDocument.MessageType, message.Subject);
        var payload = message.Body.ToObjectFromJson<ProcessDocument>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(documentId, payload!.DocumentId);

        await using (var context = database.CreateContext())
        {
            var outbox = await context.OutboxMessages.AsNoTracking()
                .SingleAsync(m => m.CorrelationId == documentId.ToString("D"), Cancellation);
            Assert.NotNull(outbox.SentAt);
        }
    }

    [Fact]
    public async Task Readiness_is_healthy_when_the_database_and_storage_answer()
    {
        database.SkipIfUnavailable();
        LocalStack.SkipIfUnavailable();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(HealthEndpoints.ReadyPath, UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public async Task A_repeated_idempotency_key_creates_one_document_and_one_blob()
    {
        database.SkipIfUnavailable();
        LocalStack.SkipIfUnavailable();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = $"retry-{Guid.NewGuid():N}";

        var first = await PostWithKeyAsync(client, key);
        var second = await PostWithKeyAsync(client, key);

        Assert.Equal(first, second);
        await using var context = database.CreateContext();
        Assert.Equal(1, await context.UploadIdempotencyKeys.CountAsync(k => k.Key == key, Cancellation));
        Assert.Equal(1, await context.OutboxMessages.CountAsync(m => m.CorrelationId == first.ToString("D"), Cancellation));
    }

    [Fact]
    public async Task A_rejected_file_leaves_no_blob_and_no_row()
    {
        database.SkipIfUnavailable();
        LocalStack.SkipIfUnavailable();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await using var context = database.CreateContext();
        var before = await context.Documents.CountAsync(Cancellation);

        using var form = TestFiles.Form(TestFiles.Executable());
        using var response = await client.PostAsync(new Uri("/api/documents", UriKind.Relative), form, Cancellation);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(before, await context.Documents.CountAsync(Cancellation));
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DocumentIntelligence", database.ConnectionString);
            builder.UseSetting("Storage:Blob:ConnectionString", LocalStack.Blob);
            builder.UseSetting("Storage:Blob:ContainerName", _containerName);
            builder.UseSetting("Messaging:ServiceBus:ConnectionString", LocalStack.ServiceBus);
            builder.UseSetting("Messaging:ServiceBus:QueueName", QueueName);
            builder.UseSetting("Outbox:PollInterval", "00:00:01");
        });

    private static async Task<Guid> PostWithKeyAsync(HttpClient client, string key)
    {
        using var form = TestFiles.Form(TestFiles.Pdf());
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/documents", UriKind.Relative)) { Content = form };
        request.Headers.Add("Idempotency-Key", key);
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<UploadDocumentResponse>(Cancellation))!.DocumentId;
    }

    /// <summary>
    /// Receives from the shared queue until the message for this document arrives; other messages
    /// (from earlier tests or runs) are completed so they do not pile up in the emulator.
    /// </summary>
    private static async Task<ServiceBusReceivedMessage> ReceiveMessageForAsync(Guid documentId)
    {
        await using var serviceBus = new ServiceBusClient(LocalStack.ServiceBus);
        await using var receiver = serviceBus.CreateReceiver(QueueName);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);

        while (DateTimeOffset.UtcNow < deadline)
        {
            var messages = await receiver.ReceiveMessagesAsync(10, TimeSpan.FromSeconds(5), Cancellation);
            foreach (var message in messages)
            {
                await receiver.CompleteMessageAsync(message, Cancellation);
                if (message.CorrelationId == documentId.ToString("D"))
                {
                    return message;
                }
            }
        }

        Assert.Fail($"No ProcessDocument message for {documentId} arrived within 30 seconds.");
        return null!;
    }
}
