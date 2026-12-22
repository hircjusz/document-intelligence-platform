namespace DocumentIntelligence.Application.Search;

/// <summary>
/// Turns text into vectors whose cosine distance reflects how close the meanings are (SRCH-8).
/// Registered only when an embedding service is configured; without it, search by meaning is off.
/// </summary>
public interface ITextEmbedder
{
    /// <summary>The model behind the vectors. Vectors of different models cannot be compared.</summary>
    string Model { get; }

    /// <param name="texts">Non-empty texts; the caller keeps the batch within the service's request limit.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>One vector per text, in the same order.</returns>
    Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}
