using System.Security.Claims;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Services.Abstractions;

namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>Reads the signed-in user from the cookie claims of the current HTTP request.</summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int? UserId => ReadInt(ClaimTypes.NameIdentifier);

    public int? VoterId => ReadInt(AppClaimTypes.VoterId);

    public UserRole? Role =>
        IsAuthenticated && Enum.TryParse<UserRole>(Principal!.FindFirstValue(ClaimTypes.Role), out var role) ? role : null;

    private int? ReadInt(string claimType)
    {
        if (!IsAuthenticated)
        {
            return null;
        }

        var value = Principal!.FindFirstValue(claimType);
        return int.TryParse(value, out var number) ? number : null;
    }
}
