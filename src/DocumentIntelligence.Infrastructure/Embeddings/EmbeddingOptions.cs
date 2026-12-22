using Microsoft.Extensions.Configuration;

namespace DocumentIntelligence.Infrastructure.Embeddings;

/// <summary>Configuration section <c>Embeddings</c>. Without an endpoint, search by meaning is off.</summary>
public sealed class EmbeddingOptions
{
    public const string SectionName = "Embeddings";

    /// <summary>The Azure OpenAI endpoint, for example https://account.openai.azure.com.</summary>
    public Uri? Endpoint { get; set; }

    /// <summary>The deployment to call; Terraform names it after its model.</summary>
    public string Model { get; set; } = "text-embedding-3-small";

    /// <summary>
    /// Azure: client ID of the app's user-assigned managed identity. Empty on a developer's machine,
    /// where the Azure CLI sign-in is used: there is no local emulator.
    /// </summary>
    public string? ManagedIdentityClientId { get; set; }

    /// <returns>The settings, or null when embeddings are not configured.</returns>
    public static EmbeddingOptions? Read(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<EmbeddingOptions>() is { Endpoint: not null } options ? options : null;
}
