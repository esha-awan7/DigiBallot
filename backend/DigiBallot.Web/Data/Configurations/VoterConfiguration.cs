using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="Voter"/> to dbo.Voters.</summary>
public sealed class VoterConfiguration : IEntityTypeConfiguration<Voter>
{
    public void Configure(EntityTypeBuilder<Voter> builder)
    {
        builder.ToTable("Voters");
        builder.HasKey(v => v.VoterId);

        builder.Property(v => v.SampleCnic).HasMaxLength(15).IsRequired();
        builder.Property(v => v.UnionCouncil).HasMaxLength(60).IsRequired();
        builder.Property(v => v.PollingStationNo).HasMaxLength(20).IsRequired();
        builder.Property(v => v.ApprovalStatus).HasConversion<string>().HasMaxLength(10).IsRequired();

        builder.HasIndex(v => v.UserId).IsUnique();
        builder.HasIndex(v => v.SampleCnic).IsUnique();
        builder.HasIndex(v => v.ApprovalStatus);

        builder.HasOne(v => v.User)
            .WithOne(u => u.Voter)
            .HasForeignKey<Voter>(v => v.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
