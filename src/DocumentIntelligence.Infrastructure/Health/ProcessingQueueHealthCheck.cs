using DocumentIntelligence.Infrastructure.Messaging;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DocumentIntelligence.Infrastructure.Health;

/// <summary>Ready while the worker's queue consumer is receiving messages.</summary>
internal sealed class ProcessingQueueHealthCheck(ProcessingQueueState state) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return Task.FromResult(state.IsReceiving
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus, "The processing queue consumer is not receiving messages."));
    }
}
