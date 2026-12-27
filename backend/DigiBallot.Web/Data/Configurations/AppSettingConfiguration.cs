using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="AppSetting"/> to dbo.AppSettings.</summary>
public sealed class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> builder)
    {
        builder.ToTable("AppSettings");
        builder.HasKey(s => s.SettingKey);

        builder.Property(s => s.SettingKey).HasMaxLength(50).IsRequired();
        builder.Property(s => s.SettingValue).HasMaxLength(200).IsRequired();
        builder.Property(s => s.UpdatedAt).HasColumnType("datetime2(0)").IsRequired();
    }
}
