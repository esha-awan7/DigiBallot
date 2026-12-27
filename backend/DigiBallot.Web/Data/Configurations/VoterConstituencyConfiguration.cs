using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="VoterConstituency"/> to dbo.VoterConstituencies.</summary>
public sealed class VoterConstituencyConfiguration : IEntityTypeConfiguration<VoterConstituency>
{
    public void Configure(EntityTypeBuilder<VoterConstituency> builder)
    {
        builder.ToTable("VoterConstituencies");
        builder.HasKey(vc => new { vc.VoterId, vc.ConstituencyType });

        builder.Property(vc => vc.ConstituencyType).HasConversion<string>().HasMaxLength(5).IsRequired();

        builder.HasOne(vc => vc.Voter)
            .WithMany(v => v.Constituencies)
            .HasForeignKey(vc => vc.VoterId)
            .OnDelete(DeleteBehavior.Cascade);

        /* In the database this is the composite FK (ConstituencyId, ConstituencyType) -> Constituencies,
           which refuses an NA slot pointing at a PA constituency. EF only needs the navigation, so it maps
           the ConstituencyId part; both columns are still written on insert and the database checks them. */
        builder.HasOne(vc => vc.Constituency)
            .WithMany()
            .HasForeignKey(vc => vc.ConstituencyId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
