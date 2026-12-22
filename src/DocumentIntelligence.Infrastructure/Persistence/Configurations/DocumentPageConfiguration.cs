using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentIntelligence.Infrastructure.Persistence.Configurations;

internal sealed class DocumentPageConfiguration : IEntityTypeConfiguration<DocumentPage>
{
    /// <summary>The full-text index uses this unique, single-column key.</summary>
    public const string PrimaryKeyName = "PK_DocumentPages";

    /// <summary>Shadow property: the model of the page's stored embeddings; null when it has none.</summary>
    public const string EmbeddingModelProperty = "EmbeddingModel";

    public void Configure(EntityTypeBuilder<DocumentPage> builder)
    {
        builder.ToTable("DocumentPages");
        builder.HasKey(p => p.Id).HasName(PrimaryKeyName);
        builder.Property(p => p.Id).UseIdentityColumn();

        builder.Property(p => p.Text).IsRequired();

        builder.HasIndex(p => new { p.DocumentId, p.PageNumber }).IsUnique();

        // Lets the indexer find pages to embed without reading their text.
        builder.Property<string?>(EmbeddingModelProperty).HasMaxLength(100);
        builder.HasIndex(EmbeddingModelProperty).IncludeProperties(nameof(DocumentPage.DocumentId));
    }
}
