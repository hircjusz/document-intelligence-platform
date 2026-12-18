using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentIntelligence.Infrastructure.Persistence.Configurations;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public const string RowVersionProperty = "RowVersion";

    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("Documents");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.Title).HasMaxLength(Document.MaxTitleLength).IsRequired();
        builder.Property(d => d.OriginalFileName).HasMaxLength(Document.MaxFileNameLength).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(d => d.UploadedBy).HasMaxLength(200).IsRequired();

        // Enums are stored as text so the database stays readable without the code.
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Language).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.FailureReason).HasConversion<string>().HasMaxLength(40);
        builder.Property(d => d.CategorySource).HasConversion<string>().HasMaxLength(20);

        // Stored as a JSON array (EF Core primitive collection).
        builder.PrimitiveCollection(d => d.Tags).HasField("_tags");

        builder.Ignore(d => d.PageCount);

        // Optimistic concurrency: the worker, the stuck-document sweeper and API edits can change
        // the same document; a stale write fails instead of overwriting (PRC-5).
        builder.Property<byte[]>(RowVersionProperty).IsRowVersion();

        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(d => d.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(d => d.Pages)
            .WithOne()
            .HasForeignKey(p => p.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(d => d.Pages).HasField("_pages");

        // Soft-deleted documents never appear in lists or search (DOC-8).
        builder.HasQueryFilter(d => !d.IsDeleted);

        builder.HasIndex(d => new { d.IsDeleted, d.Status, d.UploadedAt });
    }
}
