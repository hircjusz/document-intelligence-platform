using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.OpenTelemetry;

namespace DocumentIntelligence.ServiceDefaults;

/// <summary>
/// Where telemetry goes, read from configuration (NFR-OPS-2). Nothing is exported unless a
/// destination is configured, so local runs and tests send nothing by default:
/// <list type="bullet">
/// <item><c>APPLICATIONINSIGHTS_CONNECTION_STRING</c> (or <c>AzureMonitor:ConnectionString</c>) turns on
/// Application Insights; with <c>AzureMonitor:ManagedIdentityClientId</c> the exporter authenticates
/// with the app's user-assigned managed identity (ADR 0012).</item>
/// <item><c>OTEL_EXPORTER_OTLP_ENDPOINT</c> turns on OTLP export, for a local collector or dashboard.</item>
/// </list>
/// Sampling keeps ingestion in the free allowance: the distro's default is rate-limited sampling at
/// five traces per second; <c>AzureMonitor:TracesPerSecond</c> changes the rate and
/// <c>AzureMonitor:SamplingRatio</c> (0 to 1) switches to fixed-percentage sampling.
/// </summary>
internal sealed record TelemetrySettings(
    ExportTarget Exporters,
    string? AzureMonitorConnectionString,
    string? ManagedIdentityClientId,
    double? TracesPerSecond,
    float? SamplingRatio)
{
    public const string ConnectionStringVariable = "APPLICATIONINSIGHTS_CONNECTION_STRING";
    public const string OtlpEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";
    public const string SectionName = "AzureMonitor";

    public bool AzureMonitorEnabled => Exporters.HasFlag(ExportTarget.AzureMonitor);

    public static TelemetrySettings From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(SectionName);
        var connectionString = NullIfBlank(configuration[ConnectionStringVariable]) ?? NullIfBlank(section["ConnectionString"]);
        var otlpEndpoint = NullIfBlank(configuration[OtlpEndpointVariable]);

        var exporters = ExportTarget.None;
        if (connectionString is not null)
        {
            exporters |= ExportTarget.AzureMonitor;
        }

        if (otlpEndpoint is not null)
        {
            exporters |= ExportTarget.Otlp;
        }

        var tracesPerSecond = ReadNumber(section, "TracesPerSecond");
        if (tracesPerSecond is < 0)
        {
            throw new InvalidOperationException($"{SectionName}:TracesPerSecond must not be negative.");
        }

        var samplingRatio = ReadNumber(section, "SamplingRatio");
        if (samplingRatio is < 0 or > 1)
        {
            throw new InvalidOperationException($"{SectionName}:SamplingRatio must be between 0 and 1.");
        }

        return new TelemetrySettings(
            exporters,
            connectionString,
            NullIfBlank(section["ManagedIdentityClientId"]),
            tracesPerSecond,
            (float?)samplingRatio);
    }

    private static double? ReadNumber(IConfigurationSection section, string key)
    {
        var raw = NullIfBlank(section[key]);
        if (raw is null)
        {
            return null;
        }

        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidOperationException($"{section.Path}:{key} must be a number, not '{raw}'.");
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
