using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Configurations;

/// <summary>Maps the <see cref="Nuvanta.Domain.Entities.Notification"/> entity to its table: column names, keys, relations and constraints.</summary>
public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(e => e.NotificationID);
        builder.Property(e => e.NotificationID).ValueGeneratedOnAdd();
        builder.Property(e => e.NotificationType).HasMaxLength(50);
        builder.Property(e => e.Title).HasMaxLength(200);
        builder.Property(e => e.Message).HasMaxLength(1000);
        builder.Property(e => e.EntityType).HasMaxLength(50);
        builder.Property(e => e.IsRead).HasDefaultValue(false);
        builder.Property(e => e.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()");
        builder.Property(e => e.ReadAt).HasColumnType("datetime2(3)");

        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyID)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Notifications_CompanyID");
        builder.HasOne(d => d.User).WithMany().HasForeignKey(d => d.UserID)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Notifications_UserID");

        builder.HasIndex(e => new { e.UserID, e.IsRead, e.CreatedAt }).HasDatabaseName("IX_Notifications_User_Read_Created");
    }
}
