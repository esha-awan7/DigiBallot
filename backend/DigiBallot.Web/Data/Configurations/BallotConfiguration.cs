using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>
/// Maps <see cref="Ballot"/> to dbo.Ballots. No relationship to Voter exists (ballot privacy).
/// The application never queries this table directly: the app login has no rights on it.
/// </summary>
public sealed class BallotConfiguration : IEntityTypeConfiguration<Ballot>
{
    public void Configure(EntityTypeBuilder<Ballot> builder)
    {
        builder.ToTable("Ballots", t => t.HasTrigger("trg_Ballots_RequireActiveElection"));
        builder.HasKey(b => b.BallotId);

        builder.Property(b => b.CastAt).HasColumnType("datetime2(0)").IsRequired();

        builder.HasIndex(b => new { b.ElectionId, b.CandidateId });

        builder.HasOne<Election>()
            .WithMany()
            .HasForeignKey(b => b.ElectionId)
            .OnDelete(DeleteBehavior.NoAction);

        /* In the database this is the composite FK (ElectionId, CandidateId) -> Candidates, so the candidate
           must belong to the same election. The app never writes ballots, so EF maps the plain relationship. */
        builder.HasOne<Candidate>()
            .WithMany()
            .HasForeignKey(b => b.CandidateId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
