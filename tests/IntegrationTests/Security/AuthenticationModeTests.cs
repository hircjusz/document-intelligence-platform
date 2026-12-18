using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Documents;
using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.IntegrationTests.Documents;
using DocumentIntelligence.UnitTests.Application.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentIntelligence.IntegrationTests.Security;

/// <summary>
/// Which authentication the API runs with: the Development scheme works locally without Entra ID,
/// and outside Development the API refuses to start unauthenticated.
/// </summary>
public sealed class AuthenticationModeTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task In_development_without_entra_requests_are_signed_in_as_the_development_user()
    {
        var fakes = new UploadFakes();
        await using var factory = Factory(fakes, "Development", ("Authentication:Development:UserId", "dev-darek"));
        using var client = factory.CreateClient();
        using var form = TestFiles.Form(TestFiles.Pdf());

        using var response = await client.PostAsync(new Uri("/api/documents", UriKind.Relative), form, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<UploadDocumentResponse>(Cancellation);
        Assert.Equal("dev-darek", fakes.Documents[body!.DocumentId].UploadedBy);
    }

    [Fact]
    public async Task Outside_development_the_api_refuses_to_start_without_an_app_registration()
    {
        await using var factory = Factory(new UploadFakes(), "Production");

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("AzureAd:ClientId", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Outside_development_the_development_scheme_is_refused()
    {
        await using var factory = Factory(new UploadFakes(), "Production", ("Authentication:Scheme", "Development"));

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("only in the Development environment", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_entra_scheme_without_a_client_id_is_refused()
    {
        await using var factory = Factory(new UploadFakes(), "Development", ("Authentication:Scheme", "Entra"));

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("AzureAd:ClientId", error.Message, StringComparison.Ordinal);
    }

    private static WebApplicationFactory<Program> Factory(UploadFakes fakes, string environment, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("Outbox:Enabled", "false");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDocumentFileStore>(fakes);
                services.AddSingleton<IDocumentRepository>(fakes);
                services.AddSingleton<ICategoryRepository>(fakes);
                services.AddSingleton<IUploadIdempotency>(fakes);
                services.AddSingleton<IProcessingRequests>(fakes);
                services.AddSingleton<IUnitOfWork>(fakes);
            });
        });
}
