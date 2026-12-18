using System.Net;
using DocumentIntelligence.ServiceDefaults;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DocumentIntelligence.IntegrationTests.Hosting;

/// <summary>
/// Stage 1 task 8 (NFR-OPS-3): the API's liveness probe answers without touching dependencies,
/// the readiness probe reports unreachable dependencies as 503, and neither says which one failed.
/// </summary>
public sealed class HealthEndpointTests : IAsyncLifetime
{
    // Nothing listens on port 1: both dependencies fail fast.
    private const string UnreachableSql = "Server=127.0.0.1,1;Database=DocumentIntelligence;User ID=sa;Password=unused;Encrypt=False;Connect Timeout=1";
    private const string UnreachableBlob =
        "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;" +
        "AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;" +
        "BlobEndpoint=http://127.0.0.1:1/devstoreaccount1;";

    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseSetting("ConnectionStrings:DocumentIntelligence", UnreachableSql);
        builder.UseSetting("Storage:Blob:ConnectionString", UnreachableBlob);
        builder.UseSetting("Storage:Blob:CreateContainerIfMissing", "false");
        builder.UseSetting("Outbox:Enabled", "false");
    });

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Liveness_is_healthy_even_when_dependencies_are_down()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(new Uri(HealthEndpoints.LivePath, UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public async Task Readiness_is_503_when_dependencies_are_down_and_names_none_of_them()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(new Uri(HealthEndpoints.ReadyPath, UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(Cancellation));
        Assert.True(response.Headers.CacheControl?.NoCache ?? response.Headers.CacheControl?.NoStore ?? false);
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _factory.DisposeAsync();
}
