using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence.Repositories;

internal sealed class DocumentRepository(DocumentIntelligenceDbContext context) : IDocumentRepository
{
    public Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        context.Documents.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public Task<Document?> GetIncludingDeletedAsync(Guid id, CancellationToken cancellationToken) =>
        context.Documents.IgnoreQueryFilters().SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public void Add(Document document) => context.Documents.Add(document);
}
