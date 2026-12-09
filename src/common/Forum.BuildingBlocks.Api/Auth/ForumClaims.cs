using System.Security.Claims;

namespace Forum.BuildingBlocks.Api.Auth;

/// <summary>Who is calling, read from the validated token. Never taken from the request body.</summary>
public static class ForumClaims
{
    public const string SubjectClaim = "sub";
    public const string NameClaim = "name";

    /// <summary>The user's ID (the token's <c>sub</c>), or null if it is missing or not a Guid.</summary>
    public static Guid? FindSubject(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(SubjectClaim), out var id) ? id : null;

    public static string? FindName(this ClaimsPrincipal user) => user.FindFirstValue(NameClaim);
}
