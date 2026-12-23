using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Chats;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.IntegrationTests.Persistence;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>Chats (SRCH-9) through the API and SQL Server, with a fake agent and chats in memory.</summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class ChatEndpointsTests : IAsyncLifetime
{
    private readonly SqlServerDatabase _database;
    private readonly FakeEmbedder _embedder = new();
    private readonly FakeAgent _agent = new();
    private readonly ApiTestHost _host;
    private HttpClient _client = null!;

    public ChatEndpointsTests(SqlServerDatabase database)
    {
        _database = database;
        _host = new ApiTestHost(database) { Embedder = _embedder, ChatAgent = _agent, ChatStore = new MemoryStore() };
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _database.SkipIfUnavailable();
        _client = _host.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _host.DisposeAsync();
    }

    [Fact]
    public async Task A_chat_about_one_document_reads_only_that_document_and_can_be_opened_again()
    {
        var open = await _host.SaveEmbeddedAsync(TestDocuments.Completed("Umowa najmu", null, TestDocuments.Now, "Kaucja wynosi 4000 zł."), _embedder.Model, 0.5f);
        await _host.SaveEmbeddedAsync(TestDocuments.Completed("Inna umowa", null, TestDocuments.Now, "Kaucja wynosi 9000 zł."), _embedder.Model, 1f);

        var first = await AskAsync(new ChatRequest("Jaka kaucja?", null, open.Id));
        var second = await AskAsync(new ChatRequest("A kiedy zwrot?", first.ChatId, open.Id));

        Assert.All(_agent.Received, text => Assert.Equal("Kaucja wynosi 4000 zł.", text));
        Assert.Equal(open.Id, Assert.Single(first.Turn.Sources).DocumentId);
        Assert.Equal(first.ChatId, second.ChatId);
        var chat = await _client.GetFromJsonAsync<ChatResponse>($"/api/chats/{first.ChatId}", Cancellation);
        Assert.Equal(["Jaka kaucja?", "A kiedy zwrot?"], chat!.Turns.Select(turn => turn.Question));
        var listed = Assert.Single((await _client.GetFromJsonAsync<List<ChatSummaryResponse>>("/api/chats", Cancellation))!);
        Assert.Equal((first.ChatId, "Jaka kaucja?", 2), (listed.Id, listed.Title, listed.Questions));
    }

    [Fact]
    public async Task An_unknown_chat_is_not_found()
    {
        using var opened = await _client.GetAsync(new Uri($"/api/chats/{Guid.NewGuid()}", UriKind.Relative), Cancellation);
        using var asked = await _client.PostAsJsonAsync("/api/chats", new ChatRequest("Jaka kaucja?", Guid.NewGuid(), null), Cancellation);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (opened.StatusCode, asked.StatusCode));
    }

    [Fact]
    public async Task The_chat_is_off_without_a_chat_storage()
    {
        await using var host = new ApiTestHost(_database) { Embedder = _embedder, ChatAgent = _agent };
        using var client = host.CreateClient();

        Assert.True((await _client.GetFromJsonAsync<FeaturesResponse>("/api/features", Cancellation))!.Chat);
        Assert.False((await client.GetFromJsonAsync<FeaturesResponse>("/api/features", Cancellation))!.Chat);
        using var response = await client.PostAsJsonAsync("/api/chats", new ChatRequest("Jaka kaucja?", null, null), Cancellation);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private async Task<ChatReplyResponse> AskAsync(ChatRequest request)
    {
        using var response = await _client.PostAsJsonAsync("/api/chats", request, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ChatReplyResponse>(Cancellation))!;
    }

    private sealed class FakeAgent : IChatAgent
    {
        public ConcurrentBag<string> Received { get; } = [];

        public async Task<WrittenAnswer> AnswerAsync(
            string question, IReadOnlyList<ChatTurn> history, SearchPassages search, CancellationToken cancellationToken)
        {
            foreach (var found in await search(question, cancellationToken))
            {
                Received.Add(found.Passage.Text);
            }

            return new WrittenAnswer("Odpowiedź", [1]);
        }
    }

    private sealed class MemoryStore : IChatStore
    {
        private readonly ConcurrentDictionary<(string, Guid), Chat> _chats = new();

        public Task<Chat?> FindAsync(string userId, Guid chatId, CancellationToken cancellationToken) =>
            Task.FromResult(_chats.GetValueOrDefault((userId, chatId)));

        public Task<IReadOnlyList<ChatSummary>> ListAsync(string userId, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ChatSummary>>([.. _chats.Where(item => item.Key.Item1 == userId)
                .Select(item => new ChatSummary(item.Value.Id, item.Value.Title, item.Value.UpdatedAt, item.Value.Turns.Count))]);

        public Task CreateAsync(string userId, Chat chat, CancellationToken cancellationToken)
        {
            _chats[(userId, chat.Id)] = chat;
            return Task.CompletedTask;
        }

        public Task AddTurnAsync(string userId, Guid chatId, ChatTurn turn, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var chat = _chats[(userId, chatId)];
            _chats[(userId, chatId)] = chat with { UpdatedAt = now, Turns = [.. chat.Turns, turn] };
            return Task.CompletedTask;
        }
    }
}
