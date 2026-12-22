using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Embeddings;
using DocumentIntelligence.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence;

/// <summary>
/// EF Core context for Azure SQL Database / SQL Server (ADR 0003). The full-text catalog and
/// index are created by raw SQL in the migrations (see <see cref="FullText"/>).
/// </summary>
public sealed class DocumentIntelligenceDbContext(DbContextOptions<DocumentIntelligenceDbContext> options)
    : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentPage> DocumentPages => Set<DocumentPage>();

    public DbSet<Category> Categories => Set<Category>();

    internal DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    internal DbSet<UploadIdempotencyKey> UploadIdempotencyKeys => Set<UploadIdempotencyKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DocumentIntelligenceDbContext).Assembly);
    }
}
