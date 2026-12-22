using System.ClientModel.Primitives;
using Azure.Core;
using Azure.Identity;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Infrastructure.Azure;
using OpenAI;
using OpenAI.Embeddings;

namespace DocumentIntelligence.Infrastructure.Embeddings;

/// <summary>
/// Embeds text with Azure OpenAI (ADR 0017), signed in with Entra ID only. The client retries
/// throttling and transient errors itself.
/// </summary>
internal sealed class OpenAiTextEmbedder(EmbeddingClient client, string model) : ITextEmbedder
{
    private const string TokenScope = "https://ai.azure.com/.default";

    public string Model => model;

    public static OpenAiTextEmbedder Create(EmbeddingOptions options)
    {
        var (policy, clientOptions) = Connect(options);
#pragma warning disable OPENAI001 // The constructor with an authentication policy is still marked experimental.
        var client = new EmbeddingClient(options.Model, policy, clientOptions);
#pragma warning restore OPENAI001
        return new OpenAiTextEmbedder(client, options.Model);
    }

    /// <summary>What any client of the account needs: the sign-in and the address.</summary>
    internal static (BearerTokenPolicy Policy, OpenAIClientOptions Options) Connect(EmbeddingOptions options)
    {
        var endpoint = options.Endpoint
            ?? throw new InvalidOperationException("Embeddings are not configured. Set Embeddings:Endpoint.");
        return (
            new BearerTokenPolicy(CreateCredential(options), TokenScope),
            new OpenAIClientOptions { Endpoint = new Uri(endpoint, "/openai/v1/") });
    }

    internal static TokenCredential CreateCredential(EmbeddingOptions options) =>
        string.IsNullOrWhiteSpace(options.ManagedIdentityClientId)
            ? new AzureCliCredential()
            : AzureCredentials.Create(options.ManagedIdentityClientId);

    public async Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(
        IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        OpenAIEmbeddingCollection embeddings =
            await client.GenerateEmbeddingsAsync(texts, cancellationToken: cancellationToken);
        return [.. embeddings.OrderBy(embedding => embedding.Index).Select(embedding => embedding.ToFloats())];
    }
}
