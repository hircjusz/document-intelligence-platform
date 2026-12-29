using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Application.Search;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace DocumentIntelligence.IntegrationTests.Mcp;

/// <summary>The MCP server called by a real MCP client; only the full-text index is a fake.</summary>
public sealed class McpServerTests : IAsyncDisposable
{
    private readonly FakeIndex _index = new();
    private readonly WebApplicationFactory<Program> _factory;

    public McpServerTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Outbox:Enabled", "false");
            builder.ConfigureTestServices(services => services.AddSingleton<ISearchIndex>(_index));
        });
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Offers_only_the_read_only_search()
    {
        await using var client = await ConnectAsync();

        var tool = Assert.Single(await client.ListToolsAsync(cancellationToken: Cancellation));

        Assert.Equal("search_documents", tool.Name);
        Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
    }

    [Fact]
    public async Task Search_returns_the_document_the_page_and_an_excerpt()
    {
        await using var client = await ConnectAsync();

        var result = await SearchAsync(client, "wypowiedzenia");

        Assert.NotEqual(true, result.IsError);
        Assert.Contains(FakeIndex.DocumentId.ToString(), TextOf(result), StringComparison.Ordinal);
        Assert.Contains("okres wypowiedzenia wynosi trzy", TextOf(result), StringComparison.Ordinal);
        Assert.Equal(10, _index.Take);
    }

    [Fact]
    public async Task An_empty_query_tells_the_model_what_is_wrong()
    {
        await using var client = await ConnectAsync();

        var result = await SearchAsync(client, " ");

        Assert.True(result.IsError);
        Assert.Contains("at least one word", TextOf(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Other_errors_reveal_nothing()
    {
        _index.Failure = new InvalidOperationException("Login failed on server sql-secret");
        await using var client = await ConnectAsync();

        var result = await SearchAsync(client, "umowa");

        Assert.True(result.IsError);
        Assert.DoesNotContain("sql-secret", TextOf(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_host_name_is_refused()
    {
        // DNS rebinding: a web page reaches the local server through its own domain name.
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = JsonContent.Create(new { }) };
        request.Headers.Host = "evil.example";

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Is_not_served_outside_development()
    {
        await using var production = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("AzureAd:ClientId", "6f1b7c55-3d2e-4f7a-9a51-0c1e2d3f4a5b");
        });
        _ = production.CreateClient();

        Assert.DoesNotContain(
            production.Services.GetRequiredService<EndpointDataSource>().Endpoints,
            endpoint => endpoint is RouteEndpoint route
                && route.RoutePattern.RawText?.Contains("mcp", StringComparison.OrdinalIgnoreCase) == true);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private async Task<McpClient> ConnectAsync() => await McpClient.CreateAsync(
        new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri("http://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            _factory.CreateClient(),
            ownsHttpClient: true),
        cancellationToken: Cancellation);

    private static async Task<CallToolResult> SearchAsync(McpClient client, string query) =>
        await client.CallToolAsync("search_documents", new Dictionary<string, object?> { ["query"] = query }, cancellationToken: Cancellation);

    private static string TextOf(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private sealed class FakeIndex : ISearchIndex
    {
        public static readonly Guid DocumentId = Guid.Parse("0f5c1d1e-6a0b-4b8e-9a55-1f2e3d4c5b6a");

        public Exception? Failure { get; set; }

        public int Take { get; private set; }

        public Task<SearchIndexResult> SearchAsync(
            string fullTextCondition, Guid? categoryId, int skip, int take, CancellationToken cancellationToken)
        {
            Take = take;
            return Failure is null ? Task.FromResult(Found()) : throw Failure;
        }

        private static SearchIndexResult Found() => new(
            1,
            [new SearchIndexDocument(DocumentId, "Umowa najmu", null, null, [new SearchIndexPage(2, "Strony ustalają, że okres wypowiedzenia wynosi trzy miesiące.")])],
            []);
    }
}
