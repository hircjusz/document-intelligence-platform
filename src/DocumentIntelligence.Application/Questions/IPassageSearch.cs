using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Application.Questions;

/// <summary>A page of a Completed document that is not soft-deleted.</summary>
public sealed record PassagePage(long PageId, Guid DocumentId, string Title, int PageNumber, string Text);

/// <summary>A piece of a page that may hold the answer to a question.</summary>
public sealed record Passage(PassagePage Page, TextChunk Chunk)
{
    public string Text => Page.Text.Substring(Chunk.Start, Chunk.Length);
}

/// <summary>Finds passages for a question, best first; unlike search, several may come from one document. A category or a document narrows the search.</summary>
public interface IPassageSearch
{
    /// <summary>The stored chunks closest to an embedded question; chunks of other models are left out.</summary>
    Task<IReadOnlyList<Passage>> FindByMeaningAsync(
        ReadOnlyMemory<float> question, string model, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken);

    /// <summary>The pages that match a full-text condition best.</summary>
    Task<IReadOnlyList<PassagePage>> FindByWordsAsync(
        string fullTextCondition, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken);
}
