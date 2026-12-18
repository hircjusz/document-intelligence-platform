namespace DocumentIntelligence.ServiceDefaults;

/// <summary>Paths of the health probes (NFR-OPS-3).</summary>
public static class HealthEndpoints
{
    /// <summary>Liveness: the process is up and answers HTTP. Runs no checks.</summary>
    public const string LivePath = "/health/live";

    /// <summary>Readiness: every registered health check passes (database, storage, queue consumer).</summary>
    public const string ReadyPath = "/health/ready";

    internal const string Prefix = "/health";
}
