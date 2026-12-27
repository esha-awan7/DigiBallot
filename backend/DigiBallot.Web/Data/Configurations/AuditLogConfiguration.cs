using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="AuditLog"/> to dbo.AuditLogs (read-only for the application).</summary>
public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(a => a.LogId);

        builder.Property(a => a.TableName).HasMaxLength(50).IsRequired();
        builder.Property(a => a.Action).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(a => a.ChangedAt).HasColumnType("datetime2(0)").IsRequired();
        builder.Property(a => a.Details).IsRequired();

        builder.HasIndex(a => a.ChangedBy);
        builder.HasIndex(a => a.ChangedAt).IsDescending();

        builder.HasOne(a => a.ChangedByUser)
            .WithMany()
            .HasForeignKey(a => a.ChangedBy)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
