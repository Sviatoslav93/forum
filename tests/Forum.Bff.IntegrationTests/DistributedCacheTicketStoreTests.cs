using System.Security.Claims;
using Forum.Bff.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Forum.Bff.IntegrationTests;

public sealed class DistributedCacheTicketStoreTests
{
    private readonly MemoryDistributedCache _cache = new(Options.Create(new MemoryDistributedCacheOptions()));

    private DistributedCacheTicketStore Store => new(_cache);

    [Fact]
    public async Task Store_ThenRetrieve_ReturnsTheTicketWithItsTokens()
    {
        var key = await Store.StoreAsync(Ticket("alice@forum.test", "token-1"));

        key.ShouldStartWith(DistributedCacheTicketStore.KeyPrefix);
        var ticket = (await Store.RetrieveAsync(key)).ShouldNotBeNull();
        ticket.Principal.FindFirst("email")!.Value.ShouldBe("alice@forum.test");
        ticket.Properties.GetTokenValue(BffAuth.AccessTokenName).ShouldBe("token-1");
    }

    [Fact]
    public async Task Store_GivesEverySessionItsOwnKey()
    {
        var first = await Store.StoreAsync(Ticket("alice@forum.test", "token-1"));
        var second = await Store.StoreAsync(Ticket("alice@forum.test", "token-1"));

        first.ShouldNotBe(second);
    }

    [Fact]
    public async Task Renew_ReplacesTheStoredTicket()
    {
        var key = await Store.StoreAsync(Ticket("alice@forum.test", "token-1"));

        await Store.RenewAsync(key, Ticket("alice@forum.test", "token-2"));

        (await Store.RetrieveAsync(key))!.Properties.GetTokenValue(BffAuth.AccessTokenName).ShouldBe("token-2");
    }

    [Fact]
    public async Task Remove_DeletesTheTicket()
    {
        var key = await Store.StoreAsync(Ticket("alice@forum.test", "token-1"));

        await Store.RemoveAsync(key);

        (await Store.RetrieveAsync(key)).ShouldBeNull();
    }

    [Fact]
    public async Task Retrieve_UnknownKey_ReturnsNull() =>
        (await Store.RetrieveAsync($"{DistributedCacheTicketStore.KeyPrefix}unknown")).ShouldBeNull();

    [Fact]
    public async Task Store_AnAlreadyExpiredTicket_IsNotKept()
    {
        var ticket = Ticket("alice@forum.test", "token-1");
        ticket.Properties.ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(-1);

        var key = await Store.StoreAsync(ticket);

        (await Store.RetrieveAsync(key)).ShouldBeNull();
    }

    private static AuthenticationTicket Ticket(string email, string accessToken)
    {
        var identity = new ClaimsIdentity([new Claim("email", email)], "test", "email", "role");
        var properties = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) };
        properties.StoreTokens([new AuthenticationToken { Name = BffAuth.AccessTokenName, Value = accessToken }]);
        return new AuthenticationTicket(new ClaimsPrincipal(identity), properties, "Cookies");
    }
}
