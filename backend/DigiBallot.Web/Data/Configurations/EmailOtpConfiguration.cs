using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="EmailOtp"/> to dbo.EmailOtps.</summary>
public sealed class EmailOtpConfiguration : IEntityTypeConfiguration<EmailOtp>
{
    public void Configure(EntityTypeBuilder<EmailOtp> builder)
    {
        builder.ToTable("EmailOtps");
        builder.HasKey(o => o.OtpId);

        builder.Property(o => o.OtpHash).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(o => o.ExpiresAt).HasColumnType("datetime2(0)").IsRequired();
        builder.Property(o => o.IsUsed).IsRequired();
        builder.Property(o => o.AttemptCount).IsRequired();

        builder.HasIndex(o => o.UserId);

        builder.HasOne(o => o.User)
            .WithMany(u => u.EmailOtps)
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
