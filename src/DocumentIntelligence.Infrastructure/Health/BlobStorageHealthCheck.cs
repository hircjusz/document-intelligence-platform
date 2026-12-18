using DocumentIntelligence.Infrastructure.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DocumentIntelligence.Infrastructure.Health;

/// <summary>Ready when the documents container answers (and exists, unless it is created on first use).</summary>
internal sealed class BlobStorageHealthCheck(BlobDocumentFileStore store) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return await store.IsAvailableAsync(cancellationToken).ConfigureAwait(false)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus, "The documents container does not exist.");
    }
}
