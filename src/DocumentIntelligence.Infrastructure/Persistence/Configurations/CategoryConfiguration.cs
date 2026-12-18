using DocumentIntelligence.Domain.Categories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentIntelligence.Infrastructure.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        // The default SQL Server collation is case-insensitive, so the unique index also
        // rejects names that differ only in case (CAT-2).
        builder.Property(c => c.Name).HasMaxLength(Category.MaxNameLength).IsRequired();
        builder.HasIndex(c => c.Name).IsUnique();

        builder.PrimitiveCollection(c => c.Keywords).HasField("_keywords");

        builder.HasData(CategorySeed.All);
    }
}
