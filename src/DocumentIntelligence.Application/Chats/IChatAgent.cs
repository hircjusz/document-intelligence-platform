using DocumentIntelligence.Application.Questions;

namespace DocumentIntelligence.Application.Chats;

/// <summary>
/// Answers the next question of a chat and decides itself what to search for. Passages come from
/// uploaded files, so they are untrusted: the search must be the only tool an implementation gives the model.
/// </summary>
public interface IChatAgent
{
    /// <summary>
    /// The answer, with the numbers of the passages it is based on; not checked. The history holds the
    /// earlier turns, oldest first.
    /// </summary>
    /// <exception cref="Common.RequestValidationException">A safety filter refuses the question or a passage.</exception>
    Task<WrittenAnswer> AnswerAsync(
        string question, IReadOnlyList<ChatTurn> history, SearchPassages search, CancellationToken cancellationToken);
}

/// <summary>Finds passages for a query of the model. The caller sets the scope and the limits; the model cannot change them.</summary>
public delegate Task<IReadOnlyList<NumberedPassage>> SearchPassages(string query, CancellationToken cancellationToken);

/// <summary>A passage with its number: counted from 1 and stable within one answer, across its searches.</summary>
public sealed record NumberedPassage(int Number, Passage Passage);
