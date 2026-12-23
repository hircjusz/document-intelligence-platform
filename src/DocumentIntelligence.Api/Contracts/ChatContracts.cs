using DocumentIntelligence.Application.Chats;

namespace DocumentIntelligence.Api.Contracts;

/// <summary>Without ChatId a chat is started; without DocumentId the answer can come from all documents.</summary>
public sealed record ChatRequest(string? Question, Guid? ChatId, Guid? DocumentId);

/// <summary>A question and its answer. Answer is null, and Sources empty, when the documents do not answer it.</summary>
public sealed record ChatTurnResponse(string Question, Guid? DocumentId, string? Answer, IReadOnlyList<AnswerSourceResponse> Sources);

public sealed record ChatReplyResponse(Guid ChatId, ChatTurnResponse Turn);

public sealed record ChatResponse(Guid Id, string Title, DateTimeOffset UpdatedAt, IReadOnlyList<ChatTurnResponse> Turns);

public sealed record ChatSummaryResponse(Guid Id, string Title, DateTimeOffset UpdatedAt, int Questions);

internal static class ChatMapping
{
    public static ChatTurnResponse ToContract(this ChatTurn turn) =>
        new(turn.Question, turn.DocumentId, turn.Answer, turn.Sources.ToContract());

    public static ChatResponse ToContract(this Chat chat) =>
        new(chat.Id, chat.Title, chat.UpdatedAt, [.. chat.Turns.Select(turn => turn.ToContract())]);

    public static ChatSummaryResponse ToContract(this ChatSummary chat) => new(chat.Id, chat.Title, chat.UpdatedAt, chat.Questions);
}
