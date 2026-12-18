using DocumentIntelligence.Application.Documents.Processing;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Worker.Ocr;

/// <summary>
/// Runs <see cref="FailStuckDocuments"/> at start-up and then every
/// <see cref="ProcessingOptions.SweepInterval"/> (NFR-REL-2). The worker scales to zero, so in
/// Azure the sweep runs whenever a new message wakes the worker up.
/// </summary>
internal sealed partial class StuckDocumentSweeper(
    IServiceScopeFactory scopeFactory,
    IOptions<ProcessingOptions> options,
    TimeProvider time,
    ILogger<StuckDocumentSweeper> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var scope = scopeFactory.CreateAsyncScope();
                await using (scope.ConfigureAwait(false))
                {
                    var failed = await scope.ServiceProvider.GetRequiredService<FailStuckDocuments>().ExecuteAsync(stoppingToken);
                    if (failed > 0)
                    {
                        LogFailedStuck(failed, options.Value.StuckAfter);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // A database outage must not stop the worker; the next sweep retries.
            catch (Exception e)
#pragma warning restore CA1031
            {
                LogSweepFailed(e);
            }

            try
            {
                await Task.Delay(options.Value.SweepInterval, time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed {Count} documents stuck in Processing for more than {StuckAfter}")]
    private partial void LogFailedStuck(int count, TimeSpan stuckAfter);

    [LoggerMessage(Level = LogLevel.Error, Message = "Stuck-document sweep failed; retrying after the sweep interval")]
    private partial void LogSweepFailed(Exception exception);
}
