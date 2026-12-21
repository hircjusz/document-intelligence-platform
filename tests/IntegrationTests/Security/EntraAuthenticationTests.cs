using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using DocumentIntelligence.Api.Documents;
using DocumentIntelligence.IntegrationTests.Documents;
using DocumentIntelligence.ServiceDefaults;
using Microsoft.IdentityModel.Tokens;

namespace DocumentIntelligence.IntegrationTests.Security;

/// <summary>
/// Stage 1 task 9 (AUTH-2, AUTH-3, NFR-SEC-1, NFR-SEC-2): endpoints reject missing and foreign
/// tokens with 401 and valid tokens of non-allowlisted users or without the API scope with 403;
/// the health probes stay anonymous; CORS answers only the panel origins.
/// </summary>
public sealed class EntraAuthenticationTests(EntraTestHost host) : IClassFixture<EntraTestHost>
{
    private static readonly Uri _categories = new("/api/categories", UriKind.Relative);
    private static readonly Uri _documents = new("/api/documents", UriKind.Relative);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_request_without_a_token_gets_401()
    {
        using var client = host.CreateClient();

        using var response = await client.GetAsync(_categories, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
    }

    [Fact]
    public async Task A_token_for_another_audience_gets_401()
    {
        using var response = await GetCategoriesAsync(host.Token(audience: "api://some-other-api"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_token_from_another_issuer_gets_401()
    {
        using var response = await GetCategoriesAsync(host.Token(issuer: "https://sts.example.test/"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_token_signed_with_another_key_gets_401()
    {
        using var rsa = RSA.Create(2048);
        var foreignKey = new RsaSecurityKey(rsa) { KeyId = "test-key" };

        using var response = await GetCategoriesAsync(host.Token(signingKey: foreignKey));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_expired_token_gets_401()
    {
        using var response = await GetCategoriesAsync(host.Token(expires: DateTime.UtcNow.AddMinutes(-10)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_valid_token_of_a_user_not_on_the_allowlist_gets_403()
    {
        using var response = await GetCategoriesAsync(host.Token(objectId: EntraTestHost.OtherUser));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal("No access to this workspace", problem.RootElement.GetProperty("title").GetString());
        Assert.Equal(EntraTestHost.OtherUser, problem.RootElement.GetProperty("userId").GetString());
    }

    [Fact]
    public async Task A_valid_token_without_the_api_scope_gets_403()
    {
        using var response = await GetCategoriesAsync(host.Token(scope: "Other.Read"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("userId", await response.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_allowlisted_user_uploads_and_the_document_records_their_object_id()
    {
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", host.Token());
        using var form = TestFiles.Form(TestFiles.Pdf());

        using var response = await client.PostAsync(_documents, form, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<UploadDocumentResponse>(Cancellation);
        Assert.Equal(EntraTestHost.AllowedUser, host.Fakes.Documents[body!.DocumentId].UploadedBy);
    }

    [Theory]
    [InlineData(HealthEndpoints.LivePath)]
    [InlineData(HealthEndpoints.ReadyPath)]
    public async Task Health_probes_need_no_token(string path)
    {
        using var client = host.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Cancellation);

        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_preflight_from_the_panel_origin_is_allowed_without_a_token()
    {
        using var client = host.CreateClient();
        using var request = Preflight(EntraTestHost.PanelOrigin);

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(EntraTestHost.PanelOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var allowedHeaders = string.Join(',', response.Headers.GetValues("Access-Control-Allow-Headers"));
        Assert.Contains("authorization", allowedHeaders, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_preflight_from_another_origin_gets_no_cors_headers()
    {
        using var client = host.CreateClient();
        using var request = Preflight("https://evil.example.test");

        using var response = await client.SendAsync(request, Cancellation);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task A_cross_origin_response_exposes_the_location_and_file_name_headers_to_the_panel()
    {
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", host.Token());
        client.DefaultRequestHeaders.Add("Origin", EntraTestHost.PanelOrigin);
        using var form = TestFiles.Form(TestFiles.Pdf());

        using var response = await client.PostAsync(_documents, form, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(EntraTestHost.PanelOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var exposed = string.Join(',', response.Headers.GetValues("Access-Control-Expose-Headers"));
        Assert.Contains("Location", exposed, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Content-Disposition", exposed, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<HttpResponseMessage> GetCategoriesAsync(string token)
    {
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, _categories);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request, Cancellation);
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, _documents);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,idempotency-key");
        return request;
    }
}
