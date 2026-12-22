using Azure.Identity;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Infrastructure;
using DocumentIntelligence.Infrastructure.Embeddings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentIntelligence.UnitTests.Infrastructure.Embeddings;

public sealed class OpenAiTextEmbedderTests
{
    [Fact]
    public void Signs_in_with_the_managed_identity_when_its_client_id_is_set() =>
        Assert.IsType<ManagedIdentityCredential>(OpenAiTextEmbedder.CreateCredential(
            new EmbeddingOptions { ManagedIdentityClientId = "00000000-0000-0000-0000-00000000c1d0" }));

    [Fact]
    public void Signs_in_with_the_azure_cli_otherwise() =>
        Assert.IsType<AzureCliCredential>(OpenAiTextEmbedder.CreateCredential(new EmbeddingOptions()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Is_not_registered_without_an_endpoint(string? endpoint)
    {
        using var provider = Provider(endpoint);

        Assert.Null(provider.GetService<ITextEmbedder>());
    }

    [Fact]
    public void Is_registered_with_the_configured_model_when_an_endpoint_is_set()
    {
        using var provider = Provider("https://oai-docintel-dev.openai.azure.com/");

        Assert.Equal("test-model", provider.GetRequiredService<ITextEmbedder>().Model);
    }

    private static ServiceProvider Provider(string? endpoint) =>
        new ServiceCollection()
            .AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Embeddings:Endpoint"] = endpoint,
                ["Embeddings:Model"] = "test-model",
            }).Build())
            .BuildServiceProvider();
}
