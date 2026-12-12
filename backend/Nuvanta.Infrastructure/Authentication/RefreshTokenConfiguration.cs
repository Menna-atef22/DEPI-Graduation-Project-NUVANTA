using Nuvanta.Domain.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Nuvanta.Infrastructure.Authentication;

/// <summary>Maps the <see cref="Nuvanta.Domain.Authentication.RefreshToken"/> entity to its table: column names, keys, relations and constraints.</summary>
public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.HasKey(e => e.RefreshTokenID);
        builder.Property(e => e.RefreshTokenID).ValueGeneratedOnAdd();

        builder.Property(e => e.TokenHash)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(e => e.ReplacedByTokenHash)
            .HasMaxLength(128);

        builder.Property(e => e.DeviceInfo)
            .HasMaxLength(255);

        builder.Property(e => e.ExpiresAtUtc).HasColumnType("datetime2(3)");
        builder.Property(e => e.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(e => e.RevokedAtUtc).HasColumnType("datetime2(3)");

        builder.HasIndex(e => e.TokenHash).IsUnique().HasDatabaseName("UQ_RefreshTokens_TokenHash");
        builder.HasIndex(e => e.UserID).HasDatabaseName("IX_RefreshTokens_UserID");

        builder.HasOne(d => d.User)
            .WithMany(p => p.RefreshTokens)
            .HasForeignKey(d => d.UserID)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_RefreshTokens_UserID");
    }
}
