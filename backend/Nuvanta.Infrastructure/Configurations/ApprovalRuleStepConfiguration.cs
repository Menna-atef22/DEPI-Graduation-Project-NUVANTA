using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Configurations;

/// <summary>Maps the <see cref="Nuvanta.Domain.Entities.ApprovalRuleStep"/> entity to its table: column names, keys, relations and constraints.</summary>
public class ApprovalRuleStepConfiguration : IEntityTypeConfiguration<ApprovalRuleStep>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ApprovalRuleStep> builder)
    {
        builder.ToTable("ApprovalRuleSteps");
        builder.HasKey(e => e.ApprovalRuleStepID);
        builder.Property(e => e.ApprovalRuleStepID).ValueGeneratedOnAdd();
        builder.Property(e => e.StepType).HasMaxLength(30);
        builder.Property(e => e.IsRequired).HasDefaultValue(true);

        builder.HasOne(d => d.ApprovalRule).WithMany(p => p.Steps).HasForeignKey(d => d.ApprovalRuleID)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_ApprovalRuleSteps_ApprovalRuleID");
        builder.HasOne(d => d.RequiredRole).WithMany().HasForeignKey(d => d.RequiredRoleID)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_ApprovalRuleSteps_RequiredRoleID");

        builder.HasIndex(e => new { e.ApprovalRuleID, e.StepNumber }).IsUnique().HasDatabaseName("UX_ApprovalRuleSteps_Rule_Step");
    }
}
