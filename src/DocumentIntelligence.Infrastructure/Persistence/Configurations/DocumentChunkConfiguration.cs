using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Embeddings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentIntelligence.Infrastructure.Persistence.Configurations;

internal sealed class DocumentChunkConfiguration : IEntityTypeConfiguration<DocumentChunk>
{
    public void Configure(EntityTypeBuilder<DocumentChunk> builder)
    {
        builder.ToTable("DocumentChunks");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Embedding).HasColumnType("vector(1536)");

        // Unique, so two overlapping indexer runs cannot store a page twice.
        builder.HasIndex(c => new { c.PageId, c.Number }).IsUnique();

        builder.HasOne<DocumentPage>()
            .WithMany()
            .HasForeignKey(c => c.PageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
