using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="Election"/> to dbo.Elections.</summary>
public sealed class ElectionConfiguration : IEntityTypeConfiguration<Election>
{
    public void Configure(EntityTypeBuilder<Election> builder)
    {
        /* The table has an audit trigger. Declaring it makes EF Core avoid the OUTPUT clause,
           which SQL Server does not allow on tables with triggers. */
        builder.ToTable("Elections", t => t.HasTrigger("trg_Elections_Audit"));
        builder.HasKey(e => e.ElectionId);

        builder.Property(e => e.Title).HasMaxLength(150).IsRequired();
        builder.Property(e => e.Type)
            .HasColumnName("ElectionType")
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();
        builder.Property(e => e.StartDate).HasColumnType("datetime2(0)").IsRequired();
        builder.Property(e => e.EndDate).HasColumnType("datetime2(0)").IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(10).IsRequired();
    }
}
