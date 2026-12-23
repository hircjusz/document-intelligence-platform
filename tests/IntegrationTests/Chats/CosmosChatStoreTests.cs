using DocumentIntelligence.Application.Chats;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Infrastructure.Chats;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.Azure.Cosmos;

namespace DocumentIntelligence.IntegrationTests.Chats;

/// <summary>
/// The chat store against the Cosmos DB emulator (compose profile "chat"), in a throw-away database.
/// Skipped without DOCINTEL_TEST_COSMOS, unless DOCINTEL_REQUIRE_SQL=true (CI).
/// </summary>
public sealed class CosmosChatStoreTests : IAsyncLifetime
{
    private const string Variable = "DOCINTEL_TEST_COSMOS";

    private static readonly DateTimeOffset _now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    private readonly CosmosChatOptions _options = new()
    {
        ConnectionString = Environment.GetEnvironmentVariable(Variable),
        DatabaseName = $"test-{Guid.NewGuid():N}",
    };

    private readonly string _user = Guid.NewGuid().ToString();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        if (!string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return ValueTask.CompletedTask;
        }

        if (string.Equals(Environment.GetEnvironmentVariable(SqlServerDatabase.RequireVariable), "true", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Fail($"{SqlServerDatabase.RequireVariable}=true but {Variable} is not set.");
        }

        Assert.Skip($"Set {Variable} to run tests against the Cosmos DB emulator (see CLAUDE.md).");
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (!string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            using var client = Client();
            using var _ = await client.GetDatabase(_options.DatabaseName).DeleteStreamAsync();
        }
    }

    [Fact]
    public async Task A_chat_comes_back_with_every_turn_in_order()
    {
        using var store = CosmosChatStore.Create(_options);
        var document = Guid.NewGuid();
        var source = new AnswerSource(document, "Umowa najmu", 3, new Snippet("Kaucja wynosi 4000 zł.", [new TextSpan(0, 6)], false, true));
        var chat = new Chat(Guid.NewGuid(), "Jaka kaucja?", _now, [new ChatTurn("Jaka kaucja?", document, "4000 zł", [source])]);
        await store.CreateAsync(_user, chat, Cancellation);

        await store.AddTurnAsync(_user, chat.Id, new ChatTurn("A pies?", null, null, []), _now.AddMinutes(1), Cancellation);

        var found = await store.FindAsync(_user, chat.Id, Cancellation);
        Assert.Equal(("Jaka kaucja?", _now.AddMinutes(1)), (found!.Title, found.UpdatedAt));
        Assert.Equal(["4000 zł", null], found.Turns.Select(turn => turn.Answer));
        Assert.Equal([document, null], found.Turns.Select(turn => turn.DocumentId));
        Assert.Equivalent(source, Assert.Single(found.Turns[0].Sources), strict: true);
    }

    [Fact]
    public async Task The_list_holds_the_latest_chats_of_one_user()
    {
        using var store = CosmosChatStore.Create(_options);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await NewChatAsync(store, _user, _now.AddMinutes(i)));
        }

        await NewChatAsync(store, "someone-else", _now.AddDays(1));
        await store.AddTurnAsync(_user, ids[0], new ChatTurn("Jeszcze?", null, null, []), _now.AddHours(1), Cancellation);

        var chats = await store.ListAsync(_user, 2, Cancellation);

        Assert.Equal([(ids[0], 2), (ids[2], 1)], chats.Select(chat => (chat.Id, chat.Questions)));
    }

    [Fact]
    public async Task Another_user_cannot_open_the_chat()
    {
        using var store = CosmosChatStore.Create(_options);
        var id = await NewChatAsync(store, _user, _now);

        Assert.Null(await store.FindAsync("someone-else", id, Cancellation));
    }

    [Fact]
    public async Task Chats_expire_after_thirty_days()
    {
        using var store = CosmosChatStore.Create(_options);
        await NewChatAsync(store, _user, _now);

        using var client = Client();
        ContainerProperties container = await client.GetContainer(_options.DatabaseName, _options.ContainerName)
            .ReadContainerAsync(cancellationToken: Cancellation);

        Assert.Equal(TimeSpan.FromDays(30), TimeSpan.FromSeconds(container.DefaultTimeToLive!.Value));
    }

    private static async Task<Guid> NewChatAsync(CosmosChatStore store, string user, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        await store.CreateAsync(user, new Chat(id, "Czat", now, [new ChatTurn("Pytanie", null, null, [])]), Cancellation);
        return id;
    }

    private CosmosClient Client() => new(
        _options.ConnectionString, new CosmosClientOptions { ConnectionMode = ConnectionMode.Gateway, LimitToEndpoint = true });
}
