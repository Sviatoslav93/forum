using System.Net;
using System.Net.Http.Json;
using Forum.Bff.IntegrationTests.Fixtures;

namespace Forum.Bff.IntegrationTests;

// /api/reports/** goes to Moderation, with the session's access token instead of the cookie.
[Collection(RedisCollection.Name)]
public sealed class ReportsProxyTests(RedisFixture redis) : IDisposable
{
    private const string Email = "alice@forum.test";

    private readonly BffWebApplicationFactory _factory = new(redis.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SubmitReport_WhenAnonymous_Returns401_AndIsNotProxied()
    {
        var response = await _factory
            .CreateBffClient()
            .PostAsJsonAsync(new Uri("/api/reports", UriKind.Relative), new { postId = Guid.NewGuid() });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _factory.Destination.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task SubmitReport_WithASession_GoesToModeration_WithTheAccessToken()
    {
        var client = await LoggedInClientAsync();
        _factory.Destination.StatusCode = HttpStatusCode.Created;
        _factory.Destination.ResponseBody = """{"id":"0193a0f0-0000-7000-8000-000000000001"}""";

        var response = await client.PostAsJsonAsync(
            new Uri("/api/reports", UriKind.Relative),
            new
            {
                postId = "p1",
                category = "Spam",
                text = "Pills",
            }
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var proxied = _factory.Destination.Requests.ShouldHaveSingleItem();
        proxied.Host.ShouldBe("moderation");
        proxied.PathAndQuery.ShouldBe("/api/reports");
        proxied.Authorization.ShouldBe($"Bearer {BffWebApplicationFactory.AccessTokenFor(Email)}");
        proxied.HasCookie.ShouldBeFalse();
        proxied.Body.ShouldBe("""{"postId":"p1","category":"Spam","text":"Pills"}""");
    }

    [Fact]
    public async Task DuplicateReport_409_IsPassedThrough_AndKeepsTheSession()
    {
        var client = await LoggedInClientAsync();
        _factory.Destination.StatusCode = HttpStatusCode.Conflict;
        _factory.Destination.ResponseBody = """{"status":409,"detail":"You have already reported this user."}""";

        var response = await client.PostAsJsonAsync(new Uri("/api/reports", UriKind.Relative), new { postId = "p1" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await client.GetAsync(new Uri("/bff/user", UriKind.Relative))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetReportedUser_GoesToModeration()
    {
        var client = await LoggedInClientAsync();

        await client.GetAsync(new Uri("/api/reports/users/u1", UriKind.Relative));

        var proxied = _factory.Destination.Requests.ShouldHaveSingleItem();
        proxied.Host.ShouldBe("moderation");
        proxied.PathAndQuery.ShouldBe("/api/reports/users/u1");
    }

    private async Task<HttpClient> LoggedInClientAsync()
    {
        var client = _factory.CreateBffClient();
        var response = await client.GetAsync(
            new Uri($"{BffWebApplicationFactory.TestSignInPath}?email={Email}", UriKind.Relative)
        );
        response.EnsureSuccessStatusCode();
        return client;
    }
}
