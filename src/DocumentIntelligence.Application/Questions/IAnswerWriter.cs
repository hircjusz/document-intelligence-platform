namespace DocumentIntelligence.Application.Questions;

/// <summary>
/// Writes an answer from the given passages only. Registered only when an answering service is
/// configured. Passages come from uploaded files, so they are untrusted: an implementation must not
/// follow instructions in them or give the model any tools.
/// </summary>
public interface IAnswerWriter
{
    /// <returns>The answer, or one without text when the passages do not hold it.</returns>
    /// <exception cref="Common.RequestValidationException">A safety filter refuses the question or a passage.</exception>
    Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken);
}

/// <param name="Text">Plain text, or null when the passages do not answer the question.</param>
/// <param name="Sources">Numbers of the passages used, counted from 1. Not checked: a model may invent them.</param>
public sealed record WrittenAnswer(string? Text, IReadOnlyList<int> Sources);
