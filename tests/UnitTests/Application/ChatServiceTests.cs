using DocumentIntelligence.Application.Chats;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class ChatServiceTests
{
    private const string User = "user-1";

    private readonly StubPassages _passages = new();
    private readonly StubAgent _agent = new();
    private readonly StubStore _store = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_chat_is_kept_with_its_first_answer_and_sources()
    {
        _passages.Found = [Whole(1, "Kaucja wynosi 4000 zł.")];
        _agent.Searches = ["kaucja"];
        _agent.Reply = new WrittenAnswer(" 4000 zł ", [1]);

        var (chatId, turn) = await Service().AskAsync(User, " Jaka kaucja? ", null, null, Cancellation);

        Assert.Equal(("Jaka kaucja?", "4000 zł"), (turn.Question, turn.Answer));
        Assert.Equal(1, Assert.Single(turn.Sources).Page);
        var kept = await Service().GetAsync(User, chatId, Cancellation);
        Assert.Equal("Jaka kaucja?", kept.Title);
        Assert.Equal(turn, Assert.Single(kept.Turns));
    }

    [Fact]
    public async Task A_follow_up_gets_the_latest_turns_and_joins_the_same_chat()
    {
        var id = Keep(turns: ChatService.HistoryTurns + 2);

        var (chatId, _) = await Service().AskAsync(User, "A kiedy ją zwracają?", id, null, Cancellation);

        Assert.Equal(id, chatId);
        Assert.Equal(["2", "3", "4", "5", "6", "7"], _agent.History!.Select(turn => turn.Question));
        Assert.Equal(ChatService.HistoryTurns + 3, _store.Chats[(User, id)].Turns.Count);
    }

    [Fact]
    public async Task Every_search_stays_in_the_open_document()
    {
        var document = Guid.NewGuid();
        _agent.Searches = ["kaucja", "zwrot kaucji"];

        var (_, turn) = await Service().AskAsync(User, "Jaka kaucja?", null, document, Cancellation);

        Assert.Equal(document, turn.DocumentId);
        Assert.Equal(4, _passages.Documents.Count);
        Assert.All(_passages.Documents, searched => Assert.Equal(document, searched));
    }

    [Fact]
    public async Task Passages_keep_their_number_across_searches()
    {
        _passages.Found = [Whole(1, "Kaucja"), Whole(2, "Czynsz")];
        _agent.BeforeSearch = search => _passages.Found = search == 1 ? [Whole(3, "Media"), Whole(1, "Kaucja")] : _passages.Found;
        _agent.Searches = ["pierwsze", "drugie"];
        _agent.Reply = new WrittenAnswer("Tak", [3]);

        var (_, turn) = await Service().AskAsync(User, "Jaka kaucja?", null, null, Cancellation);

        Assert.Equal([[1, 2], [3, 1]], _agent.Received.Select(found => found.Select(p => p.Number).ToArray()));
        Assert.Equal(3, Assert.Single(turn.Sources).Page);
    }

    [Fact]
    public async Task Searches_over_the_limit_or_without_words_find_nothing()
    {
        _passages.Found = [Whole(1, "Kaucja")];
        _agent.Searches = [" ?! ", "a1", new string('b', 5000), "a4"];

        await Service().AskAsync(User, "Jaka kaucja?", null, null, Cancellation);

        Assert.Equal([0, 1, 1, 0], _agent.Received.Select(found => found.Count));
    }

    [Fact]
    public async Task An_answer_without_a_search_counts_as_not_found()
    {
        _agent.Reply = new WrittenAnswer("Z głowy: 4000 zł", [1]);

        var (_, turn) = await Service().AskAsync(User, "Jaka kaucja?", null, null, Cancellation);

        Assert.Null(turn.Answer);
        Assert.Empty(turn.Sources);
    }

    [Fact]
    public async Task A_chat_of_another_user_does_not_exist()
    {
        var id = Keep(turns: 1);

        await Assert.ThrowsAsync<NotFoundException>(() => Service().GetAsync("user-2", id, Cancellation));
        await Assert.ThrowsAsync<NotFoundException>(() => Service().AskAsync("user-2", "Jaka kaucja?", id, null, Cancellation));
        Assert.Null(_agent.History);
    }

    [Fact]
    public async Task A_full_chat_takes_no_more_questions()
    {
        var id = Keep(ChatService.MaxTurns);

        await Assert.ThrowsAsync<RequestValidationException>(() => Service().AskAsync(User, "Jaka kaucja?", id, null, Cancellation));
        Assert.Null(_agent.History);
    }

    [Fact]
    public async Task A_failing_store_is_reported_before_the_paid_call()
    {
        _store.Error = new HttpRequestException("secret-engine is down");

        var error = await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => Service().AskAsync(User, "Jaka kaucja?", Guid.NewGuid(), null, Cancellation));

        Assert.DoesNotContain("secret-engine", error.Message, StringComparison.Ordinal);
        Assert.Null(_agent.History);
    }

    [Fact]
    public async Task Without_a_store_the_chat_is_off()
    {
        var service = new ChatService(_passages, TimeProvider.System, new StubEmbedder(), _agent);

        Assert.True(Service().IsAvailable);
        Assert.False(service.IsAvailable);
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => service.AskAsync(User, "Jaka kaucja?", null, null, Cancellation));
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => service.ListAsync(User, Cancellation));
        Assert.Null(_agent.History);
    }

    private ChatService Service() => new(_passages, TimeProvider.System, new StubEmbedder(), _agent, _store);

    private Guid Keep(int turns)
    {
        var id = Guid.NewGuid();
        _store.Chats[(User, id)] = new Chat(id, "Czat", DateTimeOffset.UnixEpoch, [.. Enumerable.Range(0, turns).Select(i => new ChatTurn($"{i}", null, null, []))]);
        return id;
    }

    private static Passage Whole(int id, string text) =>
        new(new PassagePage(id, Guid.NewGuid(), $"Dokument {id}", id, text), new TextChunk(0, text.Length));

    private sealed class StubEmbedder : ITextEmbedder
    {
        public string Model => "test-model";

        public Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ReadOnlyMemory<float>>>([new float[] { 1 }]);
    }

    private sealed class StubPassages : IPassageSearch
    {
        public IReadOnlyList<Passage> Found { get; set; } = [];

        public List<Guid?> Documents { get; } = [];

        public Task<IReadOnlyList<Passage>> FindByMeaningAsync(
            ReadOnlyMemory<float> question, string model, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken)
        {
            Documents.Add(documentId);
            return Task.FromResult(Found);
        }

        public Task<IReadOnlyList<PassagePage>> FindByWordsAsync(
            string fullTextCondition, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken)
        {
            Documents.Add(documentId);
            return Task.FromResult<IReadOnlyList<PassagePage>>([]);
        }
    }

    private sealed class StubAgent : IChatAgent
    {
        public IReadOnlyList<string> Searches { get; set; } = [];

        public Action<int>? BeforeSearch { get; set; }

        public WrittenAnswer Reply { get; set; } = new("tak", [1]);

        public List<IReadOnlyList<NumberedPassage>> Received { get; } = [];

        public IReadOnlyList<ChatTurn>? History { get; private set; }

        public async Task<WrittenAnswer> AnswerAsync(
            string question, IReadOnlyList<ChatTurn> history, SearchPassages search, CancellationToken cancellationToken)
        {
            History = history;
            foreach (var query in Searches)
            {
                BeforeSearch?.Invoke(Received.Count);
                Received.Add(await search(query, cancellationToken));
            }

            return Reply;
        }
    }

    private sealed class StubStore : IChatStore
    {
        public Dictionary<(string User, Guid Id), Chat> Chats { get; } = [];

        public Exception? Error { get; set; }

        public Task<Chat?> FindAsync(string userId, Guid chatId, CancellationToken cancellationToken) =>
            Error is null ? Task.FromResult(Chats.GetValueOrDefault((userId, chatId))) : Task.FromException<Chat?>(Error);

        public Task<IReadOnlyList<ChatSummary>> ListAsync(string userId, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ChatSummary>>([]);

        public Task CreateAsync(string userId, Chat chat, CancellationToken cancellationToken)
        {
            Chats[(userId, chat.Id)] = chat;
            return Task.CompletedTask;
        }

        public Task AddTurnAsync(string userId, Guid chatId, ChatTurn turn, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var chat = Chats[(userId, chatId)];
            Chats[(userId, chatId)] = chat with { UpdatedAt = now, Turns = [.. chat.Turns, turn] };
            return Task.CompletedTask;
        }
    }
}
