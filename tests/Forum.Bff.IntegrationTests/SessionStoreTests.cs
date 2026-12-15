using System.Net;
using Forum.Bff.Auth;
using Forum.Bff.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc.Testing;
using StackExchange.Redis;

namespace Forum.Bff.IntegrationTests;

// The session cookie carries only a key: the ticket with the user's tokens lives in Redis.
[Collection(RedisCollection.Name)]
public sealed class SessionStoreTests(RedisFixture redis) : IDisposable
{
    private const string Email = "alice@forum.test";

    private readonly BffWebApplicationFactory _factory = new(redis.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SignIn_StoresTheSessionInRedis_UntilTheTokenExpires()
    {
        var before = SessionKeys();

        var (_, cookie) = await SignInAsync();

        cookie.ShouldNotContain(BffWebApplicationFactory.AccessTokenFor(Email));
        var key = SessionKeys().Except(before).ShouldHaveSingleItem();
        var ttl = (await redis.Database.KeyTimeToLiveAsync(key))!.Value;
        // The test sign-in's ticket expires in an hour, like a real access token would.
        ttl.ShouldBeInRange(TimeSpan.FromMinutes(59), TimeSpan.FromHours(1));
    }

    [Fact]
    public async Task Session_WhenItsRedisEntryIsGone_IsSignedOut()
    {
        var before = SessionKeys();
        var (client, _) = await SignInAsync();
        var key = SessionKeys().Except(before).ShouldHaveSingleItem();

        await redis.Database.KeyDeleteAsync(key);

        (await client.GetAsync(new Uri("/bff/user", UriKind.Relative))).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task Logout_RemovesTheSessionFromRedis_SoACopiedCookieStopsWorking()
    {
        var before = SessionKeys();
        var (client, cookie) = await SignInAsync();
        var key = SessionKeys().Except(before).ShouldHaveSingleItem();

        (await client.PostAsync(new Uri("/bff/logout", UriKind.Relative), content: null)).EnsureSuccessStatusCode();

        (await redis.Database.KeyExistsAsync(key)).ShouldBeFalse();
        var replay = BffWebApplicationFactory.WithCsrfHeader(
            _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false })
        );
        replay.DefaultRequestHeaders.Add("Cookie", cookie);
        (await replay.GetAsync(new Uri("/bff/user", UriKind.Relative))).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    // Signs in and returns the client together with the session cookie ("forum.session=...").
    private async Task<(HttpClient Client, string Cookie)> SignInAsync()
    {
        var client = _factory.CreateBffClient();
        var response = await client.GetAsync(
            new Uri($"{BffWebApplicationFactory.TestSignInPath}?email={Email}", UriKind.Relative)
        );
        response.EnsureSuccessStatusCode();
        var cookie = response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        cookie.ShouldStartWith($"{BffAuth.SessionCookieName}=");
        return (client, cookie);
    }

    private HashSet<RedisKey> SessionKeys() =>
        [.. redis.Server.Keys(pattern: $"{DistributedCacheTicketStore.KeyPrefix}*")];
}
