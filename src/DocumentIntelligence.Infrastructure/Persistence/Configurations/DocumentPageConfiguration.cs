using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentIntelligence.Infrastructure.Persistence.Configurations;

internal sealed class DocumentPageConfiguration : IEntityTypeConfiguration<DocumentPage>
{
    /// <summary>The full-text index uses this unique, single-column key.</summary>
    public const string PrimaryKeyName = "PK_DocumentPages";

    public void Configure(EntityTypeBuilder<DocumentPage> builder)
    {
        builder.ToTable("DocumentPages");
        builder.HasKey(p => p.Id).HasName(PrimaryKeyName);
        builder.Property(p => p.Id).UseIdentityColumn();

        builder.Property(p => p.Text).IsRequired();
        builder.Property(p => p.FoldedText).IsRequired();

        builder.HasIndex(p => new { p.DocumentId, p.PageNumber }).IsUnique();
    }
}
