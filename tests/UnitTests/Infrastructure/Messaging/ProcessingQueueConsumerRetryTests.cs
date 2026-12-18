using Azure.Messaging.ServiceBus;
using DocumentIntelligence.Application;
using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Messaging;
using DocumentIntelligence.UnitTests.Application.Processing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.UnitTests.Infrastructure.Messaging;

/// <summary>How the consumer settles messages (PRC-6), with Service Bus replaced by a recording receiver.</summary>
public sealed class ProcessingQueueConsumerRetryTests : IAsyncDisposable
{
    private readonly ProcessingFakes _fakes = new();
    private readonly RecordingReceiver _receiver = new();

    [Fact]
    public async Task A_processed_message_is_completed()
    {
        var document = _fakes.AddQueued();

        await DeliverAsync(document.Id, deliveryCount: 1);

        Assert.Equal(["complete"], _receiver.Settlements);
        Assert.Equal(DocumentStatus.Completed, document.Status);
    }

    [Fact]
    public async Task A_storage_outage_recovers_within_the_retries()
    {
        var document = _fakes.AddQueued();
        _fakes.OpenFailures.Enqueue(new IOException("Storage unavailable."));
        _fakes.OpenFailures.Enqueue(new IOException("Storage unavailable."));

        await DeliverAsync(document.Id, deliveryCount: 1);
        await DeliverAsync(document.Id, deliveryCount: 2);
        await DeliverAsync(document.Id, deliveryCount: 3);

        Assert.Equal(["abandon", "abandon", "complete"], _receiver.Settlements);
        Assert.Equal(DocumentStatus.Completed, document.Status);
    }

    [Fact]
    public async Task The_last_failed_attempt_fails_the_document_and_dead_letters_the_message()
    {
        var document = _fakes.AddQueued();
        _fakes.Extract = (_, _) => throw new InvalidOperationException("Tool crashed.");

        await DeliverAsync(document.Id, deliveryCount: 3);

        Assert.Equal(["dead-letter:RetriesExhausted"], _receiver.Settlements);
        Assert.Equal(DocumentStatus.Failed, document.Status);
        Assert.Equal(FailureReason.ProcessingError, document.FailureReason);
    }

    [Fact]
    public async Task A_malformed_message_is_dead_lettered_at_once()
    {
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString("{}"), subject: "Unknown", deliveryCount: 1);

        await Consumer().HandleMessageAsync(new ProcessMessageEventArgs(message, _receiver, CancellationToken.None));

        Assert.Equal(["dead-letter:InvalidMessage"], _receiver.Settlements);
    }

    public ValueTask DisposeAsync() => _receiver.DisposeAsync();

    private Task DeliverAsync(Guid documentId, int deliveryCount)
    {
        var body = BinaryData.FromObjectAsJson(
            new ProcessDocument(documentId, Guid.NewGuid(), ProcessingFakes.Now),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: body,
            messageId: "m-1",
            subject: ProcessDocument.MessageType,
            deliveryCount: deliveryCount);
        return Consumer().HandleMessageAsync(new ProcessMessageEventArgs(message, _receiver, CancellationToken.None));
    }

    private ProcessingQueueConsumer Consumer()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IDocumentRepository>(_fakes);
        services.AddSingleton<IDocumentFileStore>(_fakes);
        services.AddSingleton<IUnitOfWork>(_fakes);
        services.AddSingleton<ITextExtractor>(_fakes);
        services.AddSingleton<IDocumentClassifier>(_fakes);
        services.AddSingleton(TimeProvider.System);
        services.AddDocumentProcessing();
        var provider = services.BuildServiceProvider();

        return new ProcessingQueueConsumer(
            null!,
            Options.Create(new ServiceBusOptions()),
            Options.Create(new QueueConsumerOptions { MaxAttempts = 3, RetryBaseDelay = TimeSpan.Zero }),
            provider.GetRequiredService<IServiceScopeFactory>(),
            new ProcessingQueueState(),
            TimeProvider.System,
            NullLogger<ProcessingQueueConsumer>.Instance);
    }

    private sealed class RecordingReceiver : ServiceBusReceiver
    {
        public List<string> Settlements { get; } = [];

#pragma warning disable CA2215 // The mocked receiver has no connection to close.
        public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
#pragma warning restore CA2215

        public override Task CompleteMessageAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken = default)
        {
            Settlements.Add("complete");
            return Task.CompletedTask;
        }

        public override Task AbandonMessageAsync(
            ServiceBusReceivedMessage message,
            IDictionary<string, object>? propertiesToModify = null,
            CancellationToken cancellationToken = default)
        {
            Settlements.Add("abandon");
            return Task.CompletedTask;
        }

        public override Task DeadLetterMessageAsync(
            ServiceBusReceivedMessage message,
            string deadLetterReason,
            string? deadLetterErrorDescription = null,
            CancellationToken cancellationToken = default)
        {
            Settlements.Add($"dead-letter:{deadLetterReason}");
            return Task.CompletedTask;
        }
    }
}
