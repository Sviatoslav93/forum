using System.Security.Claims;
using Forum.BuildingBlocks.Api.Auth;
using Forum.Moderation.Api.Domain;

namespace Forum.Moderation.Api.Infrastructure.Auth;

/// <summary>The caller as this context's <see cref="UserId"/>: the token's subject (<see cref="ForumClaims"/>).</summary>
public static class CurrentUser
{
    public static UserId? FindUserId(this ClaimsPrincipal user) =>
        user.FindSubject() is { } id ? UserId.From(id) : null;
}
