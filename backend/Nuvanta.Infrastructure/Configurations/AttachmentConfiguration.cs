using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Configurations;

/// <summary>Maps the <see cref="Nuvanta.Domain.Entities.Attachment"/> entity to its table: column names, keys, relations and constraints.</summary>
public class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("Attachments");
        builder.HasKey(e => e.AttachmentID);
        builder.Property(e => e.AttachmentID).ValueGeneratedOnAdd();
        builder.Property(e => e.EntityType).HasMaxLength(50);
        builder.Property(e => e.FileName).HasMaxLength(255);
        builder.Property(e => e.ContentType).HasMaxLength(100);
        builder.Property(e => e.Sha256).HasMaxLength(64).IsFixedLength();
        builder.Property(e => e.UploadedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()");

        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyID)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Attachments_CompanyID");
        builder.HasOne(d => d.UploadedByUser).WithMany().HasForeignKey(d => d.UploadedBy)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Attachments_UploadedBy");
        builder.HasOne(d => d.Content).WithOne(c => c.Attachment).HasForeignKey<AttachmentContent>(c => c.AttachmentID)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_AttachmentContents_AttachmentID");

        builder.HasIndex(e => new { e.CompanyID, e.EntityType, e.EntityID }).HasDatabaseName("IX_Attachments_Entity");
    }
}

/// <summary>Maps the stored file bytes of an attachment, kept in their own table so lists never load file content.</summary>
public class AttachmentContentConfiguration : IEntityTypeConfiguration<AttachmentContent>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AttachmentContent> builder)
    {
        builder.ToTable("AttachmentContents");
        builder.HasKey(e => e.AttachmentID);
        builder.Property(e => e.AttachmentID).ValueGeneratedNever();
        builder.Property(e => e.Content).HasColumnType("varbinary(max)");
    }
}
