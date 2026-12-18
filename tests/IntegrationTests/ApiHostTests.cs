using Microsoft.AspNetCore.Mvc.Testing;

namespace DocumentIntelligence.IntegrationTests;

public sealed class ApiHostTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Api_host_starts_and_answers_requests()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        // No endpoints are mapped yet: a 404 proves the host built and the pipeline runs.
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }
}
