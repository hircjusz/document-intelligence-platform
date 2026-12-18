namespace DocumentIntelligence.Infrastructure.Health;

/// <summary>Names of the readiness checks, as they appear in the logs.</summary>
public static class HealthCheckNames
{
    public const string Database = "database";
    public const string BlobStorage = "blob-storage";
    public const string ProcessingQueue = "processing-queue";

    /// <summary>
    /// Upper bound for one check, so a hanging dependency answers the probe in time instead of
    /// holding it until the platform's probe timeout.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
}
