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

    public Task<Document?> GetForProcessingAsync(Guid id, CancellationToken cancellationToken) =>
        context.Documents.Include(d => d.Pages).SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListStuckInProcessingAsync(DateTimeOffset startedBefore, int limit, CancellationToken cancellationToken) =>
        await context.Documents
            .Where(d => d.Status == DocumentStatus.Processing && d.ProcessingStartedAt < startedBefore)
            .OrderBy(d => d.ProcessingStartedAt)
            .Select(d => d.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public void Add(Document document) => context.Documents.Add(document);
}
