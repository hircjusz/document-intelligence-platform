using DocumentIntelligence.Application.Questions;

namespace DocumentIntelligence.Application.Chats;

/// <summary>A conversation about the documents. It belongs to one user and is deleted some time after its last question.</summary>
public sealed record Chat(Guid Id, string Title, DateTimeOffset UpdatedAt, IReadOnlyList<ChatTurn> Turns);

/// <summary>
/// A question and its answer. DocumentId names the only document the answer could come from; null means
/// all documents. Answer is null when they do not answer the question.
/// </summary>
public sealed record ChatTurn(string Question, Guid? DocumentId, string? Answer, IReadOnlyList<AnswerSource> Sources);

public sealed record ChatSummary(Guid Id, string Title, DateTimeOffset UpdatedAt, int Questions);
