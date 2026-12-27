using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigiBallot.Web.Data.Configurations;

/// <summary>Maps <see cref="PoliticalParty"/> to dbo.PoliticalParties.</summary>
public sealed class PoliticalPartyConfiguration : IEntityTypeConfiguration<PoliticalParty>
{
    public void Configure(EntityTypeBuilder<PoliticalParty> builder)
    {
        builder.ToTable("PoliticalParties");
        builder.HasKey(p => p.PartyId);

        builder.Property(p => p.PartyName).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Symbol).HasMaxLength(50).IsRequired();

        builder.HasIndex(p => p.PartyName).IsUnique();
    }
}
