using DocumentIntelligence.Application.Common;

namespace DocumentIntelligence.Application.Documents;

/// <summary>
/// "Download original" (DOC-5). Kept apart from <see cref="DocumentQueries"/> so the read endpoints
/// do not depend on the file store.
/// </summary>
public sealed class DocumentContent(IDocumentReader reader, IDocumentFileStore files)
{
    /// <summary>The original file with its detected content type and original file name.</summary>
    public async Task<DocumentFile> OpenAsync(Guid id, CancellationToken cancellationToken)
    {
        var details = await reader.GetDetailsAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);
        var stream = await files.OpenReadAsync(id, cancellationToken)
            ?? throw new NotFoundException($"The original file of document {id} was not found.");
        return new DocumentFile(stream, details.ContentType, details.OriginalFileName);
    }
}
