using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Configurations;

/// <summary>Maps the <see cref="Nuvanta.Domain.Entities.InventoryCategory"/> entity to its table: column names, keys, relations and constraints.</summary>
public class InventoryCategoryConfiguration : IEntityTypeConfiguration<InventoryCategory>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<InventoryCategory> builder)
    {
        builder.ToTable("InventoryCategories");

        builder.HasKey(e => e.InventoryCategoryID);

        builder.Property(e => e.InventoryCategoryID)
            .ValueGeneratedOnAdd();
        builder.Property(e => e.CategoryName)
            .HasMaxLength(150);

        builder.HasOne(d => d.Company)
            .WithMany(p => p.InventoryCategories)
            .HasForeignKey(d => d.CompanyID)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_InventoryCategories_CompanyID");
    }
}
