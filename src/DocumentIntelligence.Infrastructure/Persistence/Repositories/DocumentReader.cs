using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence.Repositories;

/// <summary>Read side over EF Core; the Documents query filter hides soft-deleted documents (DOC-8).</summary>
internal sealed class DocumentReader(DocumentIntelligenceDbContext context) : IDocumentReader
{
    public async Task<DocumentList> ListAsync(DocumentListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var documents = context.Documents.AsNoTracking();

        var filtered = query.Status switch
        {
            DocumentStatusFilter.Completed => documents.Where(d => d.Status == DocumentStatus.Completed),
            DocumentStatusFilter.Processing => documents.Where(d => d.Status == DocumentStatus.Queued || d.Status == DocumentStatus.Processing),
            DocumentStatusFilter.Failed => documents.Where(d => d.Status == DocumentStatus.Failed),
            _ => documents,
        };

        if (query.CategoryId is { } categoryId)
        {
            filtered = filtered.Where(d => d.CategoryId == categoryId);
        }

        var total = await filtered.CountAsync(cancellationToken);

        var ordered = (query.Sort, query.Direction) switch
        {
            (DocumentSort.Title, SortDirection.Ascending) => filtered.OrderBy(d => d.Title).ThenBy(d => d.Id),
            (DocumentSort.Title, _) => filtered.OrderByDescending(d => d.Title).ThenBy(d => d.Id),
            (_, SortDirection.Ascending) => filtered.OrderBy(d => d.UploadedAt).ThenBy(d => d.Id),
            _ => filtered.OrderByDescending(d => d.UploadedAt).ThenBy(d => d.Id),
        };

        var items = await ordered
            .Skip(query.Paging.Skip)
            .Take(query.Paging.PageSize)
            .Select(d => new DocumentListItem(
                d.Id,
                d.Title,
                d.Status,
                d.CategoryId,
                context.Categories.Where(c => c.Id == d.CategoryId).Select(c => c.Name).FirstOrDefault(),
                d.Pages.Count,
                d.UploadedAt))
            .ToListAsync(cancellationToken);

        var byStatus = await documents
            .GroupBy(d => d.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, cancellationToken);
        int Count(DocumentStatus status) => byStatus.GetValueOrDefault(status);
        var statusCounts = new DocumentStatusCounts(
            byStatus.Values.Sum(),
            Count(DocumentStatus.Completed),
            Count(DocumentStatus.Queued) + Count(DocumentStatus.Processing),
            Count(DocumentStatus.Failed));

        var categoryCounts = await context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDocumentCount(c.Id, c.Name, context.Documents.Count(d => d.CategoryId == c.Id)))
            .ToListAsync(cancellationToken);

        return new DocumentList(items, total, query.Paging.Page, query.Paging.PageSize, statusCounts, categoryCounts);
    }

    public async Task<DocumentDetails?> GetDetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await context.Documents
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new
            {
                Document = d,
                PageCount = d.Pages.Count,
                CategoryName = context.Categories.Where(c => c.Id == d.CategoryId).Select(c => c.Name).FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var d = row.Document;
        var category = d.CategoryId is { } categoryId && row.CategoryName is not null
            ? new DocumentCategory(categoryId, row.CategoryName, d.CategorySource ?? CategorySource.Automatic, d.CategoryConfidence)
            : null;

        return new DocumentDetails(
            d.Id,
            d.Title,
            d.Status,
            d.FailureReason,
            category,
            d.Language,
            d.Tags,
            d.OriginalFileName,
            d.ContentType,
            d.SizeBytes,
            row.PageCount,
            d.UploadedBy,
            d.UploadedAt,
            d.ProcessedAt);
    }

    public Task<DocumentStatusView?> GetStatusAsync(Guid id, CancellationToken cancellationToken) =>
        context.Documents
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new DocumentStatusView(d.Id, d.Status, d.FailureReason, d.Pages.Count, d.ProcessedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PageText>?> GetPagesAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await context.Documents.AnyAsync(d => d.Id == id, cancellationToken))
        {
            return null;
        }

        return await context.DocumentPages
            .AsNoTracking()
            .Where(p => p.DocumentId == id)
            .OrderBy(p => p.PageNumber)
            .Select(p => new PageText(p.PageNumber, p.Text))
            .ToListAsync(cancellationToken);
    }
}
