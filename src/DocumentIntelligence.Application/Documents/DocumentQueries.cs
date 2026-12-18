using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Application.Documents;

/// <summary>Read use cases for the documents list and details (DOC-1–DOC-4, DOC-9, DET-1, DET-2, DET-5).</summary>
public sealed class DocumentQueries(IDocumentReader reader)
{
    public Task<DocumentList> ListAsync(DocumentListQuery query, CancellationToken cancellationToken) =>
        reader.ListAsync(query, cancellationToken);

    public async Task<DocumentDetails> GetDetailsAsync(Guid id, CancellationToken cancellationToken) =>
        await reader.GetDetailsAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);

    public async Task<DocumentStatusView> GetStatusAsync(Guid id, CancellationToken cancellationToken) =>
        await reader.GetStatusAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);

    public async Task<IReadOnlyList<PageText>> GetTextAsync(Guid id, CancellationToken cancellationToken) =>
        await reader.GetPagesAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);

    /// <summary>Pages of one document that contain the query, with offsets in the full page text (DET-5).</summary>
    public async Task<IReadOnlyList<PageMatches>> SearchInDocumentAsync(Guid id, string? text, CancellationToken cancellationToken)
    {
        var query = SearchQuery.Parse(text);
        var pages = await GetTextAsync(id, cancellationToken);
        return SearchService.FindInPages(pages.Select(p => (p.Page, p.Text)), query);
    }
}
