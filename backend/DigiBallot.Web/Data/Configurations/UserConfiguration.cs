using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="User"/> to dbo.Users.</summary>
public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.UserId);

        builder.Property(u => u.FullName).HasMaxLength(100).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(254).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(256).IsRequired();
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(u => u.IsEmailVerified).IsRequired();
        builder.Property(u => u.CreatedAt).HasColumnType("datetime2(0)").IsRequired();
        builder.Property(u => u.EmailVerifiedAt).HasColumnType("datetime2(0)");

        builder.HasIndex(u => u.Email).IsUnique();
    }
}
