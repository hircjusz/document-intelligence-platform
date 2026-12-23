using System.Net;
using System.Text.Json;
using DocumentIntelligence.Application.Chats;
using DocumentIntelligence.Infrastructure.Azure;
using Microsoft.Azure.Cosmos;
using ConnectionMode = DocumentIntelligence.Infrastructure.Azure.ConnectionMode;

namespace DocumentIntelligence.Infrastructure.Chats;

/// <summary>
/// Chats in Azure Cosmos DB (ADR 0020): one item per chat, partitioned by its owner, so every call stays
/// in the partition of one user. The container deletes a chat 30 days after its last question.
/// </summary>
internal sealed class CosmosChatStore(CosmosClient client, CosmosChatOptions options, bool createIfMissing) : IChatStore, IDisposable
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    // Azure: Terraform sets the same policy, and the app's role does not allow creating containers.
    private const int LifetimeSeconds = 30 * 24 * 60 * 60;

    private readonly Container _container = client.GetContainer(options.DatabaseName, options.ContainerName);
    private bool _created = !createIfMissing;

    public static CosmosChatStore Create(CosmosChatOptions options)
    {
        var mode = AzureCredentials.Resolve(
            "Chat storage",
            options.ConnectionString,
            options.Endpoint?.ToString(),
            options.ManagedIdentityClientId,
            $"{CosmosChatOptions.SectionName}:{nameof(CosmosChatOptions.ConnectionString)}",
            $"{CosmosChatOptions.SectionName}:{nameof(CosmosChatOptions.Endpoint)}",
            $"{CosmosChatOptions.SectionName}:{nameof(CosmosChatOptions.ManagedIdentityClientId)}");
        var clientOptions = new CosmosClientOptions
        {
            // The emulator supports only the gateway, and it is fast enough for a few calls per question.
            ConnectionMode = Microsoft.Azure.Cosmos.ConnectionMode.Gateway,
            LimitToEndpoint = true,
            UseSystemTextJsonSerializerWithOptions = _json,
        };
        var client = mode == ConnectionMode.ConnectionString
            ? new CosmosClient(options.ConnectionString, clientOptions)
            : new CosmosClient(options.Endpoint!.ToString(), AzureCredentials.Create(options.ManagedIdentityClientId!), clientOptions);
        return new CosmosChatStore(client, options, createIfMissing: mode == ConnectionMode.ConnectionString);
    }

    public async Task<Chat?> FindAsync(string userId, Guid chatId, CancellationToken cancellationToken)
    {
        await EnsureCreatedAsync(cancellationToken);
        try
        {
            ChatItem item = await _container.ReadItemAsync<ChatItem>(
                chatId.ToString(), new PartitionKey(userId), cancellationToken: cancellationToken);
            return new Chat(item.Id, item.Title, item.UpdatedAt, item.Turns);
        }
        catch (CosmosException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<ChatSummary>> ListAsync(string userId, int take, CancellationToken cancellationToken)
    {
        await EnsureCreatedAsync(cancellationToken);
        var query = new QueryDefinition(
            "SELECT TOP @take c.id, c.title, c.updatedAt, ARRAY_LENGTH(c.turns) AS questions FROM c ORDER BY c.updatedAt DESC")
            .WithParameter("@take", take);
        using var pages = _container.GetItemQueryIterator<ChatSummary>(
            query, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });
        var chats = new List<ChatSummary>();
        while (pages.HasMoreResults)
        {
            chats.AddRange(await pages.ReadNextAsync(cancellationToken));
        }

        return chats;
    }

    public async Task CreateAsync(string userId, Chat chat, CancellationToken cancellationToken)
    {
        await EnsureCreatedAsync(cancellationToken);
        await _container.CreateItemAsync(
            new ChatItem(chat.Id, userId, chat.Title, chat.UpdatedAt, chat.Turns),
            new PartitionKey(userId),
            cancellationToken: cancellationToken);
    }

    // A patch, so two questions sent at once from two tabs are both kept.
    public Task AddTurnAsync(string userId, Guid chatId, ChatTurn turn, DateTimeOffset now, CancellationToken cancellationToken) =>
        _container.PatchItemAsync<ChatItem>(
            chatId.ToString(),
            new PartitionKey(userId),
            [PatchOperation.Add("/turns/-", turn), PatchOperation.Set("/updatedAt", now)],
            new PatchItemRequestOptions { EnableContentResponseOnWrite = false },
            cancellationToken);

    public void Dispose() => client.Dispose();

    private async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        if (_created)
        {
            return;
        }

        Database database = await client.CreateDatabaseIfNotExistsAsync(options.DatabaseName, cancellationToken: cancellationToken);
        await database.CreateContainerIfNotExistsAsync(
            new ContainerProperties(options.ContainerName, "/userId") { DefaultTimeToLive = LifetimeSeconds },
            cancellationToken: cancellationToken);
        _created = true;
    }

    private sealed record ChatItem(Guid Id, string UserId, string Title, DateTimeOffset UpdatedAt, IReadOnlyList<ChatTurn> Turns);
}
