using System.Diagnostics;
using System.Net;
using DocumentIntelligence.Infrastructure.Telemetry;
using DocumentIntelligence.ServiceDefaults;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace DocumentIntelligence.IntegrationTests.Hosting;

/// <summary>
/// Stage 1 task 8 (NFR-OPS-1, NFR-OPS-2): with an export destination configured the API traces
/// its requests, puts the document ID on the request span, and does not trace health probes.
/// An OTLP endpoint where nothing listens stands in for Application Insights; the spans are read
/// from an in-memory exporter added next to it.
/// </summary>
public sealed class TelemetryTests : IAsyncLifetime
{
    private readonly List<Activity> _spans = [];
    private readonly WebApplicationFactory<Program> _factory;

    public TelemetryTests()
    {
        // The distro reports its own usage statistics to Microsoft unless this is set; tests send nothing.
        Environment.SetEnvironmentVariable("APPLICATIONINSIGHTS_SDKSTATS_DISABLED", "true");
        Environment.SetEnvironmentVariable("APPLICATIONINSIGHTS_SDKSTATS_DISABLED_ALL", "true");
        Environment.SetEnvironmentVariable("APPLICATIONINSIGHTS_STATSBEAT_DISABLED", "true");
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "http://127.0.0.1:1");
            builder.UseSetting("Outbox:Enabled", "false");
            builder.ConfigureServices(services =>
                services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(_spans)));
        });
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Document_requests_carry_the_document_id_and_health_probes_are_not_traced()
    {
        var documentId = Guid.NewGuid();
        using var client = _factory.CreateClient();

        // The analysis endpoint answers without the database, so the test needs no stack.
        using (var response = await client.GetAsync(new Uri($"/api/documents/{documentId}/analysis", UriKind.Relative), Cancellation))
        {
            Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
        }

        using (var response = await client.GetAsync(new Uri(HealthEndpoints.LivePath, UriKind.Relative), Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // The server span ends after the response has reached the client, so wait for it.
        var analysisPath = $"/api/documents/{documentId}/analysis";
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(10);
        while (!Snapshot().Any(s => s.GetTagItem("url.path") as string == analysisPath) && DateTimeOffset.UtcNow < deadline)
        {
            _factory.Services.GetRequiredService<TracerProvider>().ForceFlush();
            await Task.Delay(50, Cancellation);
        }

        // The tracer sees every request in the test process, so other tests' requests may show up too.
        var requests = Snapshot().Where(s => s.Kind == ActivityKind.Server).ToList();
        var analysis = Assert.Single(requests, s => s.GetTagItem("url.path") as string == analysisPath);
        Assert.Equal(documentId.ToString("D"), analysis.GetTagItem(DocumentTelemetry.DocumentIdTag));
        Assert.DoesNotContain(requests, s => (s.GetTagItem("url.path") as string)?.StartsWith("/health", StringComparison.Ordinal) == true);
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    private List<Activity> Snapshot()
    {
        lock (_spans)
        {
            return [.. _spans];
        }
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();
}
