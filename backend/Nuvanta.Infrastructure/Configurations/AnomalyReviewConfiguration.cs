using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Configurations;

/// <summary>Maps the <see cref="Nuvanta.Domain.Entities.AnomalyReview"/> entity to its table: column names, keys, relations and constraints.</summary>
public class AnomalyReviewConfiguration : IEntityTypeConfiguration<AnomalyReview>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AnomalyReview> builder)
    {
        builder.ToTable("AnomalyReviews");
        builder.HasKey(e => e.AnomalyReviewID);
        builder.Property(e => e.AnomalyReviewID).ValueGeneratedOnAdd();
        builder.Property(e => e.RuleCode).HasMaxLength(50);
        builder.Property(e => e.SourceType).HasMaxLength(50);
        builder.Property(e => e.Decision).HasMaxLength(20);
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.Property(e => e.ReviewedAt).HasColumnType("datetime2(3)");

        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyID)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_AnomalyReviews_CompanyID");
        builder.HasOne(d => d.ReviewedByUser).WithMany().HasForeignKey(d => d.ReviewedBy)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_AnomalyReviews_ReviewedBy");

        builder.HasIndex(e => new { e.CompanyID, e.RuleCode, e.SourceType, e.SourceID })
            .IsUnique().HasDatabaseName("UX_AnomalyReviews_Source");
    }
}
