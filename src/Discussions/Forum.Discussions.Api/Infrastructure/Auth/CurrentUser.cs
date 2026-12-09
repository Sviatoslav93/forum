using System.Security.Claims;
using Forum.Discussions.Api.Domain;

namespace Forum.Discussions.Api.Infrastructure.Auth;

/// <summary>Who is calling, read from the validated token. Never taken from the request body.</summary>
public static class CurrentUser
{
    public const string SubjectClaim = "sub";
    public const string NameClaim = "name";

    public static UserId? FindUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(SubjectClaim), out var id) ? UserId.From(id) : null;

    public static string? FindName(this ClaimsPrincipal user) => user.FindFirstValue(NameClaim);
}
