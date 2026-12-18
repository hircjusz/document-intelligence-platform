using System.Reflection;
using Azure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenTelemetry;
using OpenTelemetry;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace DocumentIntelligence.ServiceDefaults;

/// <summary>
/// What every host of the platform shares: telemetry (logs, traces and metrics to Application
/// Insights and/or OTLP when configured) and the health probe endpoints.
/// </summary>
public static class ServiceDefaultsExtensions
{
    /// <summary>Namespace of every service in the telemetry resource (cloud role name prefix).</summary>
    public const string ServiceNamespace = "document-intelligence";

    /// <summary>Activity sources of the platform's own spans (for example document processing).</summary>
    public const string ActivitySourcePattern = "DocumentIntelligence.*";

    /// <summary>
    /// Adds telemetry and the health check service. Call it first, on the host builder.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="serviceName">The service name in telemetry, for example <c>api</c> or <c>worker-ocr</c>.</param>
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder, string serviceName)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        builder.Services.AddHealthChecks();
        AddTelemetry(builder, serviceName, TelemetrySettings.From(builder.Configuration));
        return builder;
    }

    /// <summary>
    /// Maps <see cref="HealthEndpoints.LivePath"/> and <see cref="HealthEndpoints.ReadyPath"/>. Both are
    /// anonymous (probes carry no token) and answer only <c>Healthy</c>, <c>Degraded</c> or
    /// <c>Unhealthy</c>, with 503 for Unhealthy; which dependency failed, and why, goes to the logs
    /// only, never to the caller (NFR-OPS-3).
    /// </summary>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapHealthChecks(HealthEndpoints.LivePath, new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous();
        endpoints.MapHealthChecks(HealthEndpoints.ReadyPath, new HealthCheckOptions())
            .AllowAnonymous();
        return endpoints;
    }

    internal static bool IsHealthProbe(HttpContext context) =>
        context.Request.Path.StartsWithSegments(HealthEndpoints.Prefix, StringComparison.OrdinalIgnoreCase);

    private static void AddTelemetry(IHostApplicationBuilder builder, string serviceName, TelemetrySettings settings)
    {
        if (settings.Exporters == ExportTarget.None)
        {
            return;
        }

        builder.Services.AddOpenTelemetry()
            .UseMicrosoftOpenTelemetry(options =>
            {
                options.Exporters = settings.Exporters;
                if (settings.AzureMonitorEnabled)
                {
                    options.AzureMonitor.ConnectionString = settings.AzureMonitorConnectionString;
                    if (settings.ManagedIdentityClientId is { } clientId)
                    {
                        options.AzureMonitor.Credential = new ManagedIdentityCredential(
                            ManagedIdentityId.FromUserAssignedClientId(clientId));
                    }

                    if (settings.SamplingRatio is { } ratio)
                    {
                        options.AzureMonitor.SamplingRatio = ratio;
                        options.AzureMonitor.TracesPerSecond = null;
                    }

                    if (settings.TracesPerSecond is { } rate)
                    {
                        options.AzureMonitor.TracesPerSecond = rate;
                    }
                }
            })
            .ConfigureResource(resource => resource.AddService(
                serviceName,
                serviceNamespace: ServiceNamespace,
                serviceVersion: Assembly.GetEntryAssembly()?.GetName().Version?.ToString()));

        builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddSource(ActivitySourcePattern));

        // Probes arrive every few seconds; tracing them would only spend the ingestion allowance.
        builder.Services.Configure<AspNetCoreTraceInstrumentationOptions>(options =>
        {
            var previous = options.Filter;
            options.Filter = context => !IsHealthProbe(context) && (previous?.Invoke(context) ?? true);
        });

        // Log scopes (DocumentId, MessageId) become custom dimensions, so one document can be
        // followed from upload through processing (NFR-OPS-1).
        builder.Services.Configure<OpenTelemetryLoggerOptions>(options =>
        {
            options.IncludeScopes = true;
            options.IncludeFormattedMessage = true;
        });
    }
}
