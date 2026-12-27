using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="Candidate"/> to dbo.Candidates.</summary>
public sealed class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        /* Audit trigger: see ElectionConfiguration for why it is declared. */
        builder.ToTable("Candidates", t => t.HasTrigger("trg_Candidates_Audit"));
        builder.HasKey(c => c.CandidateId);

        builder.Property(c => c.FullName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.ScrutinyStatus).HasConversion<string>().HasMaxLength(10).IsRequired();

        builder.HasIndex(c => new { c.ElectionId, c.ConstituencyId, c.FullName }).IsUnique();
        builder.HasIndex(c => new { c.ElectionId, c.ConstituencyId, c.PartyId })
            .IsUnique()
            .HasFilter("[PartyId] IS NOT NULL");

        /* The database also has UQ_Candidates_ElectionId_CandidateId, the target of the composite FK from Ballots. */
        builder.HasIndex(c => new { c.ElectionId, c.CandidateId }).IsUnique();

        builder.HasOne(c => c.Election)
            .WithMany(e => e.Candidates)
            .HasForeignKey(c => c.ElectionId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(c => c.Constituency)
            .WithMany(k => k.Candidates)
            .HasForeignKey(c => c.ConstituencyId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(c => c.Party)
            .WithMany(p => p.Candidates)
            .HasForeignKey(c => c.PartyId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
