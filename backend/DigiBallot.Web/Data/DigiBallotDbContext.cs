using DigiBallot.Web.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Data;

/// <summary>
/// EF Core unit of work for the DigiBallot database (database-first: the mappings in
/// <c>Data/Configurations</c> are written by hand to match <c>database/DigiBallot.sql</c>; no migrations).
/// </summary>
public class DigiBallotDbContext(DbContextOptions<DigiBallotDbContext> options) : DbContext(options)
{
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Constituency> Constituencies => Set<Constituency>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Voter> Voters => Set<Voter>();
    public DbSet<VoterConstituency> VoterConstituencies => Set<VoterConstituency>();
    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();
    public DbSet<PoliticalParty> PoliticalParties => Set<PoliticalParty>();
    public DbSet<Election> Elections => Set<Election>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<VoterEligibility> VoterEligibility => Set<VoterEligibility>();
    public DbSet<VoterParticipation> VoterParticipation => Set<VoterParticipation>();
    public DbSet<Ballot> Ballots => Set<Ballot>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DigiBallotDbContext).Assembly);
    }
}
