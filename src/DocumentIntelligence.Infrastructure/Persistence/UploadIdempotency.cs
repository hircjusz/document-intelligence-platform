using DocumentIntelligence.Application.Documents.Upload;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence;

internal sealed class UploadIdempotency(DocumentIntelligenceDbContext context, TimeProvider time) : IUploadIdempotency
{
    public async Task<Guid?> FindDocumentAsync(string uploadedBy, string key, CancellationToken cancellationToken) =>
        await context.UploadIdempotencyKeys
            .AsNoTracking()
            .Where(k => k.UploadedBy == uploadedBy && k.Key == key)
            .Select(k => (Guid?)k.DocumentId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Remember(string uploadedBy, string key, Guid documentId) =>
        context.UploadIdempotencyKeys.Add(new UploadIdempotencyKey(uploadedBy, key, documentId, time.GetUtcNow()));
}
