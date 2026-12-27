namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>Custom claim types stored in the authentication cookie.</summary>
public static class AppClaimTypes
{
    public const string VoterId = "digiballot:voter_id";
}

/// <summary>Role names used in [Authorize(Roles = ...)]; equal to the UserRole enum names.</summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Voter = "Voter";
    public const string AdminOrVoter = "Admin,Voter";
}
