using System.Diagnostics;
using DocumentIntelligence.Infrastructure.Messaging;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Infrastructure.Outbox;

/// <summary>
/// Sends unsent outbox messages to the processing queue, oldest first, after each commit that
/// added messages and every poll interval otherwise. A message that fails stays unsent and is
/// retried on the next pass. With several API replicas a message may be sent twice; consumers
/// are idempotent and the message ID is stable (NFR-REL-1).
/// </summary>
internal sealed partial class OutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    OutboxSignal signal,
    IOptions<OutboxOptions> options,
    TimeProvider time,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchPendingAsync(stoppingToken).ConfigureAwait(false);
                await signal.WaitAsync(options.Value.PollInterval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The loop must survive a database outage; it retries after the interval.
            catch (Exception e)
#pragma warning restore CA1031
            {
                LogPassFailed(e);
                await Task.Delay(options.Value.PollInterval, time, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Sends one batch at a time until no unsent message is left or a send fails.</summary>
    internal async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        while (await DispatchBatchAsync(cancellationToken).ConfigureAwait(false))
        {
        }
    }

    /// <returns>True when a full batch was sent and more messages may be waiting.</returns>
    private async Task<bool> DispatchBatchAsync(CancellationToken cancellationToken)
    {
        var scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var context = scope.ServiceProvider.GetRequiredService<DocumentIntelligenceDbContext>();
            var queue = scope.ServiceProvider.GetRequiredService<IProcessingQueue>();

            var batch = await context.OutboxMessages
                .Where(m => m.SentAt == null)
                .OrderBy(m => m.CreatedAt)
                .Take(options.Value.BatchSize)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            var allSent = true;
            foreach (var message in batch)
            {
                // The correlation ID is the document ID: the send span carries it, and the Service Bus
                // SDK propagates this trace to the worker in the message (NFR-OPS-1).
                using var activity = DocumentTelemetry.Source.StartActivity($"Send {message.Type}");
                activity?.SetTag(DocumentTelemetry.DocumentIdTag, message.CorrelationId);
                activity?.SetTag("messaging.message.id", message.Id.ToString("D"));
                try
                {
                    await queue.SendAsync(message.Id.ToString("D"), message.Type, message.Payload, message.CorrelationId, cancellationToken)
                        .ConfigureAwait(false);
                    message.MarkSent(time.GetUtcNow());
                    LogSent(message.Type, message.CorrelationId);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    activity?.SetStatus(ActivityStatusCode.Error, e.GetType().Name);
                    message.MarkFailed($"{e.GetType().Name}: {e.Message}");
                    LogSendFailed(e, message.Type, message.CorrelationId, message.Attempts);
                    allSent = false;
                    break; // Keep order and avoid hammering a queue that is down.
                }
            }

            await context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            return allSent && batch.Count == options.Value.BatchSize;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent {MessageType} for document {DocumentId} to the processing queue")]
    private partial void LogSent(string messageType, string documentId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending {MessageType} for document {DocumentId} failed (attempt {Attempt}); will retry")]
    private partial void LogSendFailed(Exception exception, string messageType, string documentId, int attempt);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox dispatch pass failed; retrying after the poll interval")]
    private partial void LogPassFailed(Exception exception);
}
