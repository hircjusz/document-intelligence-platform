using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentIntelligence.Infrastructure.Persistence.Configurations;

internal sealed class UploadIdempotencyKeyConfiguration : IEntityTypeConfiguration<UploadIdempotencyKey>
{
    /// <summary>A violation of this key means a concurrent upload with the same key won.</summary>
    public const string PrimaryKeyName = "PK_UploadIdempotencyKeys";

    public void Configure(EntityTypeBuilder<UploadIdempotencyKey> builder)
    {
        builder.ToTable("UploadIdempotencyKeys");
        builder.HasKey(k => new { k.UploadedBy, k.Key }).HasName(PrimaryKeyName);
        builder.Property(k => k.UploadedBy).HasMaxLength(UploadIdempotencyKey.MaxUploadedByLength);
        builder.Property(k => k.Key).HasMaxLength(UploadPolicy.MaxIdempotencyKeyLength).IsUnicode(false);

        builder.HasOne<Document>()
            .WithMany()
            .HasForeignKey(k => k.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
