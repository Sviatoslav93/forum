using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;

namespace Forum.Bff.Auth;

// Server-side sessions: the cookie handler keeps the authentication ticket (the user's claims and
// tokens) here and puts only the returned key in the session cookie. Backed by Redis (see
// BffAuth), so sessions survive a BFF restart, are shared by every BFF instance, and end for good
// when the user logs out: a copy of the cookie then points at nothing.
internal sealed class DistributedCacheTicketStore(IDistributedCache cache) : ITicketStore
{
    public const string KeyPrefix = "forum:bff:session:";

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        var key = KeyPrefix + Guid.NewGuid().ToString("N");
        await RenewAsync(key, ticket);
        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) => RenewAsync(key, ticket, CancellationToken.None);

    public async Task RenewAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        // The entry lives exactly as long as the session (the access token's expiry, see BffAuth).
        var expiresUtc = ticket.Properties.ExpiresUtc;
        if (expiresUtc <= DateTimeOffset.UtcNow)
        {
            // Already over: nothing to keep, and the cache refuses an expiry in the past.
            await cache.RemoveAsync(key, cancellationToken);
            return;
        }

        await cache.SetAsync(
            key,
            TicketSerializer.Default.Serialize(ticket),
            new DistributedCacheEntryOptions { AbsoluteExpiration = expiresUtc },
            cancellationToken
        );
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key) => RetrieveAsync(key, CancellationToken.None);

    public async Task<AuthenticationTicket?> RetrieveAsync(string key, CancellationToken cancellationToken)
    {
        var bytes = await cache.GetAsync(key, cancellationToken);
        return bytes is null ? null : TicketSerializer.Default.Deserialize(bytes);
    }

    public Task RemoveAsync(string key) => RemoveAsync(key, CancellationToken.None);

    public Task RemoveAsync(string key, CancellationToken cancellationToken) =>
        cache.RemoveAsync(key, cancellationToken);
}
