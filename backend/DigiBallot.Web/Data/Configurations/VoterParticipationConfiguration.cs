using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>
/// Maps <see cref="VoterParticipation"/> to dbo.VoterParticipation.
/// No navigation to Ballot exists or can exist: there is no link between who voted and what was voted.
/// </summary>
public sealed class VoterParticipationConfiguration : IEntityTypeConfiguration<VoterParticipation>
{
    public void Configure(EntityTypeBuilder<VoterParticipation> builder)
    {
        builder.ToTable("VoterParticipation");
        builder.HasKey(p => p.ParticipationId);

        /* UQ_VoterParticipation_VoterId_ElectionId: the duplicate-vote guard. */
        builder.HasIndex(p => new { p.VoterId, p.ElectionId }).IsUnique();
        builder.HasIndex(p => p.ElectionId);

        builder.HasOne<Voter>()
            .WithMany()
            .HasForeignKey(p => p.VoterId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Election>()
            .WithMany()
            .HasForeignKey(p => p.ElectionId)
            .OnDelete(DeleteBehavior.NoAction);

        /* Composite FK (VoterId, ElectionId) -> VoterEligibility: only an eligible voter can participate. */
        builder.HasOne<VoterEligibility>()
            .WithMany()
            .HasForeignKey(p => new { p.VoterId, p.ElectionId })
            .OnDelete(DeleteBehavior.NoAction);
    }
}
