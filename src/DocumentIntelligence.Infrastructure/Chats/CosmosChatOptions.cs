using Microsoft.Extensions.Configuration;

namespace DocumentIntelligence.Infrastructure.Chats;

/// <summary>Configuration section <c>Chat:Cosmos</c>. Without a connection string or an endpoint, the chat is off.</summary>
public sealed class CosmosChatOptions
{
    public const string SectionName = "Chat:Cosmos";

    /// <summary>Local only: the Cosmos DB emulator. Its database and container are created on first use.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Azure: the account endpoint, for example https://account.documents.azure.com.</summary>
    public Uri? Endpoint { get; set; }

    /// <summary>Azure: client ID of the app's user-assigned managed identity.</summary>
    public string? ManagedIdentityClientId { get; set; }

    public string DatabaseName { get; set; } = "docintel";

    public string ContainerName { get; set; } = "chats";

    /// <returns>The settings, or null when no chat storage is configured.</returns>
    public static CosmosChatOptions? Read(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<CosmosChatOptions>() is { } options
            && (options.Endpoint is not null || !string.IsNullOrWhiteSpace(options.ConnectionString))
            ? options
            : null;
}
