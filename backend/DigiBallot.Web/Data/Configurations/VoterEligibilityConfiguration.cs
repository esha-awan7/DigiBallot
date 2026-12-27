using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="VoterEligibility"/> to dbo.VoterEligibility.</summary>
public sealed class VoterEligibilityConfiguration : IEntityTypeConfiguration<VoterEligibility>
{
    public void Configure(EntityTypeBuilder<VoterEligibility> builder)
    {
        builder.ToTable("VoterEligibility");
        builder.HasKey(ve => new { ve.VoterId, ve.ElectionId });

        builder.HasIndex(ve => ve.ElectionId);

        builder.HasOne(ve => ve.Voter)
            .WithMany(v => v.Eligibilities)
            .HasForeignKey(ve => ve.VoterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ve => ve.Election)
            .WithMany(e => e.Eligibilities)
            .HasForeignKey(ve => ve.ElectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
