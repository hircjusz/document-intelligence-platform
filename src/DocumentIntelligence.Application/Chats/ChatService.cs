using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Application.Chats;

/// <summary>
/// Conversations about the documents (ADR 0019, ADR 0020). Like single questions, an answer without a
/// source among the passages found for it counts as not found.
/// </summary>
/// <param name="passages">Finds candidate passages.</param>
/// <param name="clock">Dates the chats.</param>
/// <param name="embedder">Null when embeddings are not configured: the feature is off.</param>
/// <param name="agent">Null when no answering service is configured: the feature is off.</param>
/// <param name="store">Null when no chat storage is configured: the feature is off.</param>
public sealed class ChatService(
    IPassageSearch passages, TimeProvider clock, ITextEmbedder? embedder = null, IChatAgent? agent = null, IChatStore? store = null)
{
    public const int MaxTurns = 50;
    public const int MaxSearches = 3;
    public const int ListLength = 20;

    /// <summary>Earlier turns sent along with a question; each one costs tokens every time.</summary>
    public const int HistoryTurns = 6;

    private const int TitleLength = 80;
    private const string NoChat = "The chat is not available right now. Try again later.";

    private static readonly TimeSpan _storeLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _answerLimit = TimeSpan.FromSeconds(75);

    public bool IsAvailable => embedder is not null && agent is not null && store is not null;

    public Task<IReadOnlyList<ChatSummary>> ListAsync(string userId, CancellationToken cancellationToken) =>
        StoreAsync((chats, token) => chats.ListAsync(userId, ListLength, token), cancellationToken);

    public async Task<Chat> GetAsync(string userId, Guid chatId, CancellationToken cancellationToken) =>
        await StoreAsync((chats, token) => chats.FindAsync(userId, chatId, token), cancellationToken)
            ?? throw new NotFoundException("This chat does not exist or has expired. Start a new one.");

    /// <summary>
    /// Answers the question and keeps it. Without <paramref name="chatId"/> it starts a chat; with
    /// <paramref name="documentId"/> the answer can come only from that document.
    /// </summary>
    public async Task<(Guid ChatId, ChatTurn Turn)> AskAsync(
        string userId, string? text, Guid? chatId, Guid? documentId, CancellationToken cancellationToken)
    {
        var question = QuestionService.Validate(text);
        if (embedder is null || agent is null)
        {
            throw Off();
        }

        // Before the paid call, so a chat that cannot be read or is full costs nothing.
        var chat = chatId is { } id ? await GetAsync(userId, id, cancellationToken) : null;
        if (chat?.Turns.Count >= MaxTurns)
        {
            throw RequestValidationException.For("question", "This chat is full. Start a new one.");
        }

        if (store is null)
        {
            throw Off();
        }

        var found = new List<Passage>();
        var searches = 0;
        var written = await ExternalCall.RunAsync(
            token => agent.AnswerAsync(question, [.. (chat?.Turns ?? []).TakeLast(HistoryTurns)], SearchAsync, token),
            _answerLimit,
            NoChat,
            cancellationToken);

        var answer = QuestionService.Ground(question, written, found);
        var turn = new ChatTurn(question, documentId, answer.Text, answer.Sources);
        var now = clock.GetUtcNow();
        var savedId = chat?.Id ?? Guid.NewGuid();
        await StoreAsync(
            async (chats, token) =>
            {
                await (chat is null
                    ? chats.CreateAsync(userId, new Chat(savedId, TitleOf(question), now, [turn]), token)
                    : chats.AddTurnAsync(userId, savedId, turn, now, token));
                return true;
            },
            cancellationToken);
        return (savedId, turn);

        async Task<IReadOnlyList<NumberedPassage>> SearchAsync(string query, CancellationToken token)
        {
            query = query.Trim();
            query = query.Length > QuestionService.MaxLength ? query[..QuestionService.MaxLength] : query;
            if (++searches > MaxSearches || TextFolding.Words(query).Count == 0)
            {
                return [];
            }

            var numbered = new List<NumberedPassage>();
            foreach (var passage in await QuestionService.FindPassagesAsync(passages, embedder, query, null, documentId, token))
            {
                var index = found.FindIndex(p => p.Page.PageId == passage.Page.PageId && p.Chunk == passage.Chunk);
                if (index < 0)
                {
                    found.Add(passage);
                    index = found.Count - 1;
                }

                numbered.Add(new NumberedPassage(index + 1, passage));
            }

            return numbered;
        }
    }

    private static ServiceUnavailableException Off() => new("The chat is not switched on.");

    private static string TitleOf(string question) =>
        question.Length <= TitleLength ? question : string.Concat(question.AsSpan(0, TitleLength - 1).TrimEnd(), "…");

    private Task<T> StoreAsync<T>(Func<IChatStore, CancellationToken, Task<T>> call, CancellationToken cancellationToken) =>
        store is null
            ? throw Off()
            : ExternalCall.RunAsync(token => call(store, token), _storeLimit, NoChat, cancellationToken);
}
