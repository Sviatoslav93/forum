using Microsoft.AspNetCore.Identity;

namespace Forum.Identity.Api.Auth;

// Blocking an account sets an Identity lockout that never ends. It is told apart from the
// brute-force lockout the login page sets after failed passwords (minutes long): that one only
// guards the password page, while a block also stops the authorize and token endpoints, so a
// stranger who knows a user's email can't cut that user off by failing logins on purpose.
public static class AccountBlock
{
    public static readonly DateTimeOffset BlockedUntil = DateTimeOffset.MaxValue;

    public static async Task<bool> IsBlockedAsync(UserManager<IdentityUser> userManager, IdentityUser user)
    {
        ArgumentNullException.ThrowIfNull(userManager);
        return await userManager.GetLockoutEndDateAsync(user) == BlockedUntil;
    }
}
