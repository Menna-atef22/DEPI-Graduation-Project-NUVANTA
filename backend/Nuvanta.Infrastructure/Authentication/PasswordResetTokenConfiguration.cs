using Nuvanta.Domain.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Nuvanta.Infrastructure.Authentication;

/// <summary>Maps the <see cref="Nuvanta.Domain.Authentication.PasswordResetToken"/> entity to its table: column names, keys, relations and constraints.</summary>
public class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("PasswordResetTokens");

        builder.HasKey(e => e.PasswordResetTokenID);
        builder.Property(e => e.PasswordResetTokenID).ValueGeneratedOnAdd();

        builder.Property(e => e.TokenHash)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(e => e.ExpiresAtUtc).HasColumnType("datetime2(3)");
        builder.Property(e => e.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(e => e.UsedAtUtc).HasColumnType("datetime2(3)");

        builder.HasIndex(e => e.TokenHash).IsUnique().HasDatabaseName("UQ_PasswordResetTokens_TokenHash");
        builder.HasIndex(e => e.UserID).HasDatabaseName("IX_PasswordResetTokens_UserID");

        builder.HasOne(d => d.User)
            .WithMany(p => p.PasswordResetTokens)
            .HasForeignKey(d => d.UserID)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_PasswordResetTokens_UserID");
    }
}
