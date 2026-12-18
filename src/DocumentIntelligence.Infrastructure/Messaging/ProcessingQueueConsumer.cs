using System.Diagnostics;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Outbox;
using DocumentIntelligence.Infrastructure.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Infrastructure.Messaging;

/// <summary>
/// Receives <see cref="ProcessDocument"/> messages from the processing queue (peek-lock) and hands
/// each to <see cref="ProcessDocumentHandler"/> in its own scope. A handled message is completed.
/// A message whose handling throws is released after a back-off and redelivered by Service Bus;
/// on the last attempt the document is failed with ProcessingError and the message is
/// dead-lettered, so it is never lost silently (PRC-6). Malformed messages are dead-lettered at once.
/// </summary>
internal sealed partial class ProcessingQueueConsumer(
    ServiceBusClient client,
    IOptions<ServiceBusOptions> serviceBusOptions,
    IOptions<QueueConsumerOptions> options,
    IServiceScopeFactory scopeFactory,
    ProcessingQueueState state,
    TimeProvider time,
    ILogger<ProcessingQueueConsumer> logger) : BackgroundService
{
    internal const string InvalidMessageReason = "InvalidMessage";
    internal const string RetriesExhaustedReason = "RetriesExhausted";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var processor = client.CreateProcessor(serviceBusOptions.Value.QueueName, new ServiceBusProcessorOptions
        {
            ReceiveMode = ServiceBusReceiveMode.PeekLock,
            AutoCompleteMessages = false,
            MaxConcurrentCalls = Math.Max(1, options.Value.MaxConcurrentCalls),
            MaxAutoLockRenewalDuration = options.Value.MaxLockRenewal,
            PrefetchCount = 0,
        });
        await using (processor.ConfigureAwait(false))
        {
            processor.ProcessMessageAsync += HandleMessageAsync;
            processor.ProcessErrorAsync += HandleErrorAsync;

            await processor.StartProcessingAsync(stoppingToken);
            state.Started();
            LogStarted(serviceBusOptions.Value.QueueName);
            try
            {
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Host is stopping.
            }
            finally
            {
                state.Stopped();
            }

            await processor.StopProcessingAsync(CancellationToken.None);
        }
    }

    internal async Task HandleMessageAsync(ProcessMessageEventArgs args)
    {
        var message = args.Message;
        if (!TryRead(message, out var request))
        {
            LogInvalidMessage(message.MessageId, message.Subject);
            await args.DeadLetterMessageAsync(message, InvalidMessageReason, "Not a valid ProcessDocument message.", CancellationToken.None);
            return;
        }

        // The document ID follows the document from upload through processing (NFR-OPS-1).
        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            [DocumentTelemetry.DocumentIdProperty] = request.DocumentId,
            ["MessageId"] = message.MessageId,
        });

        // A child of the Service Bus SDK's receive span when the SDK is instrumented.
        using var activity = DocumentTelemetry.Source.StartActivity("ProcessDocument");
        DocumentTelemetry.TagDocument(activity, request.DocumentId);
        activity?.SetTag("messaging.message.id", message.MessageId);
        activity?.SetTag("messaging.servicebus.message.delivery_count", message.DeliveryCount);

        try
        {
            var outcome = await HandleInScopeAsync(request, args.CancellationToken);
            activity?.SetTag("docintel.processing.result", outcome.Result.ToString());
            LogHandled(request.DocumentId, outcome.Result, outcome.PageCount, outcome.FailureReason, message.DeliveryCount);
            await args.CompleteMessageAsync(message, CancellationToken.None);
        }
        catch (OperationCanceledException) when (args.CancellationToken.IsCancellationRequested)
        {
            // Shutting down: release the message so another replica picks it up at once.
            await args.AbandonMessageAsync(message, cancellationToken: CancellationToken.None);
        }
#pragma warning disable CA1031 // Any fault is retried, and dead-lettered after the last attempt.
        catch (Exception e)
#pragma warning restore CA1031
        {
            activity?.SetStatus(ActivityStatusCode.Error, e.GetType().Name);
            await HandleFailureAsync(args, request, e);
        }
    }

    private async Task<ProcessingOutcome> HandleInScopeAsync(ProcessDocument request, CancellationToken cancellationToken)
    {
        var scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var handler = scope.ServiceProvider.GetRequiredService<ProcessDocumentHandler>();
            return await handler.HandleAsync(request, cancellationToken);
        }
    }

    private async Task HandleFailureAsync(ProcessMessageEventArgs args, ProcessDocument request, Exception exception)
    {
        var message = args.Message;
        if (!RetryPolicy.IsLastAttempt(message.DeliveryCount, options.Value.MaxAttempts))
        {
            var delay = RetryPolicy.Delay(message.DeliveryCount, options.Value.RetryBaseDelay, options.Value.RetryMaxDelay);
            LogWillRetry(exception, request.DocumentId, message.DeliveryCount, options.Value.MaxAttempts, delay);
            try
            {
                await Task.Delay(delay, time, args.CancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Shutting down: release it now.
            }

            await args.AbandonMessageAsync(message, cancellationToken: CancellationToken.None);
            return;
        }

        LogRetriesExhausted(exception, request.DocumentId, message.DeliveryCount);
        try
        {
            var scope = scopeFactory.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                await scope.ServiceProvider.GetRequiredService<ProcessDocumentHandler>()
                    .FailAfterRetriesAsync(request.DocumentId, CancellationToken.None);
            }
        }
#pragma warning disable CA1031 // The message must still be dead-lettered; the stuck-document sweep fails the document later.
        catch (Exception e)
#pragma warning restore CA1031
        {
            LogFailDocumentFailed(e, request.DocumentId);
        }

        var description = $"{exception.GetType().Name}: {exception.Message}";
        await args.DeadLetterMessageAsync(
            message,
            RetriesExhaustedReason,
            description.Length > 1000 ? description[..1000] : description,
            CancellationToken.None);
    }

    private Task HandleErrorAsync(ProcessErrorEventArgs args)
    {
        LogReceiveError(args.Exception, args.ErrorSource.ToString(), args.EntityPath);
        return Task.CompletedTask;
    }

    internal static bool TryRead(ServiceBusReceivedMessage message, out ProcessDocument request)
    {
        request = null!;
        if (!string.Equals(message.Subject, ProcessDocument.MessageType, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            var payload = message.Body.ToObjectFromJson<ProcessDocument>(EfProcessingRequests.JsonOptions);
            if (payload is null || payload.DocumentId == Guid.Empty)
            {
                return false;
            }

            request = payload;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Receiving processing messages from queue {QueueName}")]
    private partial void LogStarted(string queueName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Document {DocumentId}: {Result} (pages {PageCount}, reason {FailureReason}, delivery {DeliveryCount})")]
    private partial void LogHandled(Guid documentId, ProcessingResult result, int pageCount, FailureReason? failureReason, int deliveryCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Processing document {DocumentId} failed on delivery {DeliveryCount} of {MaxAttempts}; retrying in {Delay}")]
    private partial void LogWillRetry(Exception exception, Guid documentId, int deliveryCount, int maxAttempts, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Error, Message = "Processing document {DocumentId} failed on the last delivery ({DeliveryCount}); failing the document and dead-lettering the message")]
    private partial void LogRetriesExhausted(Exception exception, Guid documentId, int deliveryCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not mark document {DocumentId} as failed; the stuck-document sweep will")]
    private partial void LogFailDocumentFailed(Exception exception, Guid documentId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Dead-lettering message {MessageId} with subject {Subject}: not a valid ProcessDocument message")]
    private partial void LogInvalidMessage(string messageId, string? subject);

    [LoggerMessage(Level = LogLevel.Error, Message = "Service Bus error ({ErrorSource}) on {EntityPath}")]
    private partial void LogReceiveError(Exception exception, string errorSource, string entityPath);
}
