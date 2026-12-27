using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>The signed-in user, read from the authentication cookie claims.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    int? UserId { get; }

    /// <summary>Set only for voters. Always taken from the cookie, never from a form.</summary>
    int? VoterId { get; }

    UserRole? Role { get; }
}
