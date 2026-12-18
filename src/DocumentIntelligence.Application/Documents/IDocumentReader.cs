namespace DocumentIntelligence.Application.Documents;

/// <summary>Read side of documents. Soft-deleted documents are never returned (DOC-8).</summary>
public interface IDocumentReader
{
    Task<DocumentList> ListAsync(DocumentListQuery query, CancellationToken cancellationToken);

    Task<DocumentDetails?> GetDetailsAsync(Guid id, CancellationToken cancellationToken);

    Task<DocumentStatusView?> GetStatusAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Extracted text per page in page order, or null when the document does not exist.</summary>
    Task<IReadOnlyList<PageText>?> GetPagesAsync(Guid id, CancellationToken cancellationToken);
}
