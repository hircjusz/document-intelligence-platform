using DocumentIntelligence.Application.Questions;

namespace DocumentIntelligence.Api.Contracts;

public sealed record QuestionRequest(string? Question, Guid? CategoryId);

/// <summary>A page the answer is based on; the excerpt is the beginning of the passage.</summary>
public sealed record AnswerSourceResponse(Guid DocumentId, string Title, int Page, SnippetResponse Excerpt);

/// <summary>Answer is null, and Sources empty, when the documents do not answer the question.</summary>
public sealed record AnswerResponse(string Question, string? Answer, IReadOnlyList<AnswerSourceResponse> Sources);

internal static class QuestionMapping
{
    public static AnswerResponse ToContract(this Answer answer) => new(
        answer.Question,
        answer.Text,
        answer.Sources.ToContract());

    public static IReadOnlyList<AnswerSourceResponse> ToContract(this IReadOnlyList<AnswerSource> sources) =>
        [.. sources.Select(s => new AnswerSourceResponse(s.DocumentId, s.Title, s.Page, s.Excerpt.ToContract()))];
}
