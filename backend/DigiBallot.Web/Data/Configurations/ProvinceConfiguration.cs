using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="Province"/> to dbo.Provinces.</summary>
public sealed class ProvinceConfiguration : IEntityTypeConfiguration<Province>
{
    public void Configure(EntityTypeBuilder<Province> builder)
    {
        builder.ToTable("Provinces");
        builder.HasKey(p => p.ProvinceId);

        builder.Property(p => p.ProvinceName).HasMaxLength(50).IsRequired();
        builder.Property(p => p.ProvinceCode).HasMaxLength(5).IsRequired();

        builder.HasIndex(p => p.ProvinceName).IsUnique();
        builder.HasIndex(p => p.ProvinceCode).IsUnique();
    }
}
