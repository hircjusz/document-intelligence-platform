namespace DocumentIntelligence.Application.Chats;

/// <summary>Keeps chats. Every call names the owner, and a chat of someone else is the same as no chat.</summary>
public interface IChatStore
{
    Task<Chat?> FindAsync(string userId, Guid chatId, CancellationToken cancellationToken);

    /// <summary>The latest chats of the user, newest first.</summary>
    Task<IReadOnlyList<ChatSummary>> ListAsync(string userId, int take, CancellationToken cancellationToken);

    Task CreateAsync(string userId, Chat chat, CancellationToken cancellationToken);

    Task AddTurnAsync(string userId, Guid chatId, ChatTurn turn, DateTimeOffset now, CancellationToken cancellationToken);
}
