using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="Constituency"/> to dbo.Constituencies.</summary>
public sealed class ConstituencyConfiguration : IEntityTypeConfiguration<Constituency>
{
    public void Configure(EntityTypeBuilder<Constituency> builder)
    {
        builder.ToTable("Constituencies");
        builder.HasKey(c => c.ConstituencyId);

        builder.Property(c => c.Code).HasMaxLength(20).IsRequired();
        builder.Property(c => c.Type)
            .HasColumnName("ConstituencyType")
            .HasConversion<string>()
            .HasMaxLength(5)
            .IsRequired();

        builder.HasIndex(c => c.Code).IsUnique();

        /* The database also has UQ_Constituencies_ConstituencyId_ConstituencyType, the target of the
           composite FK from VoterConstituencies. The service layer never changes Type after creation. */
        builder.HasIndex(c => new { c.ConstituencyId, c.Type }).IsUnique();

        builder.HasOne(c => c.City)
            .WithMany(city => city.Constituencies)
            .HasForeignKey(c => c.CityId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
