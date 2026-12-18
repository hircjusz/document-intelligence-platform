using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence;

internal sealed class DocumentRepository(DocumentIntelligenceDbContext context) : IDocumentRepository
{
    public Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        context.Documents.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public void Add(Document document) => context.Documents.Add(document);

    public Task<bool> CategoryExistsAsync(Guid categoryId, CancellationToken cancellationToken) =>
        context.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken);
}
