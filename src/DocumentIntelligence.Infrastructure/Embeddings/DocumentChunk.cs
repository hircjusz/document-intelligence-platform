using Microsoft.Data.SqlTypes;

namespace DocumentIntelligence.Infrastructure.Embeddings;

/// <summary>
/// The embedding of one piece of a page (ADR 0017). Holds only offsets: the text stays in the page,
/// and the row is deleted with it.
/// </summary>
internal sealed class DocumentChunk
{
    public long Id { get; private set; }

    public required long PageId { get; init; }

    /// <summary>One-based position within the page.</summary>
    public required int Number { get; init; }

    public required int Start { get; init; }

    public required int Length { get; init; }

    public required SqlVector<float> Embedding { get; init; }
}
