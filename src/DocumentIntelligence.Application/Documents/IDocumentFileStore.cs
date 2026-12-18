namespace DocumentIntelligence.Application.Documents;

/// <summary>Original files of documents (Blob Storage in Infrastructure).</summary>
public interface IDocumentFileStore
{
    /// <summary>Opens the original file for reading, or returns null when it is missing.</summary>
    Task<Stream?> OpenReadAsync(Guid documentId, CancellationToken cancellationToken);
}
