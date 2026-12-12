using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Configurations;

/// <summary>Maps the <see cref="Nuvanta.Domain.Entities.Role"/> entity to its table: column names, keys, relations and constraints.</summary>
public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");

        builder.HasKey(e => e.RoleID);

        builder.Property(e => e.RoleID)
            .ValueGeneratedOnAdd();
        builder.Property(e => e.RoleName)
            .HasMaxLength(100);
        builder.Property(e => e.HierarchyLevel);
        builder.Property(e => e.IsTechnicalOnly)
            .HasDefaultValue(false);
        builder.Property(e => e.DataScope)
            .HasMaxLength(30);

        builder.HasOne(d => d.Company)
            .WithMany(p => p.Roles)
            .HasForeignKey(d => d.CompanyID)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Roles_CompanyID");

        builder.HasOne(d => d.ReportsToRole)
            .WithMany(p => p.SubordinateRoles)
            .HasForeignKey(d => d.ReportsToRoleID)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Roles_ReportsToRoleID");
    }
}
