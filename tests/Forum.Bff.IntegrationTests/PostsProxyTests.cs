using System.Net;
using System.Net.Http.Json;
using Forum.Bff.Auth;
using Forum.Bff.IntegrationTests.Fixtures;

namespace Forum.Bff.IntegrationTests;

// /api/posts/** goes to Discussions, with the session's access token instead of the cookie.
[Collection(RedisCollection.Name)]
public sealed class PostsProxyTests(RedisFixture redis) : IDisposable
{
    private const string Email = "alice@forum.test";

    private readonly BffWebApplicationFactory _factory = new(redis.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Posts_WhenAnonymous_Returns401_AndIsNotProxied(string method)
    {
        var client = _factory.CreateBffClient();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), "/api/posts"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _factory.Destination.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task ListPosts_WithASession_IsProxied_WithTheAccessToken_AndWithoutTheCookie()
    {
        var client = await LoggedInClientAsync();
        _factory.Destination.ResponseBody = """{"items":[],"nextCursor":"abc"}""";

        var response = await client.GetAsync(new Uri("/api/posts?limit=5&before=abc", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("\"nextCursor\":\"abc\"");
        var proxied = _factory.Destination.Requests.ShouldHaveSingleItem();
        proxied.Method.ShouldBe(HttpMethod.Get);
        proxied.PathAndQuery.ShouldBe("/api/posts?limit=5&before=abc");
        proxied.Authorization.ShouldBe($"Bearer {BffWebApplicationFactory.AccessTokenFor(Email)}");
        proxied.HasCookie.ShouldBeFalse();
    }

    [Fact]
    public async Task CreatePost_WithASession_ForwardsTheBody_AndTheApiAnswer()
    {
        var client = await LoggedInClientAsync();
        _factory.Destination.StatusCode = HttpStatusCode.Created;
        _factory.Destination.ResponseBody = """{"id":"0193a0f0-0000-7000-8000-000000000001"}""";

        var response = await client.PostAsJsonAsync(new Uri("/api/posts", UriKind.Relative), new { content = "Hi" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var proxied = _factory.Destination.Requests.ShouldHaveSingleItem();
        proxied.Method.ShouldBe(HttpMethod.Post);
        proxied.PathAndQuery.ShouldBe("/api/posts");
        proxied.Body.ShouldBe("""{"content":"Hi"}""");
    }

    [Fact]
    public async Task CreatePost_WithoutCsrfHeader_IsRejected_AndIsNotProxied()
    {
        var client = await LoggedInClientAsync();
        client.DefaultRequestHeaders.Remove(BffAuth.CsrfHeaderName);

        var response = await client.PostAsJsonAsync(new Uri("/api/posts", UriKind.Relative), new { content = "Hi" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _factory.Destination.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task ApiAnswers401_EndsTheBffSession()
    {
        var client = await LoggedInClientAsync();
        _factory.Destination.StatusCode = HttpStatusCode.Unauthorized;
        _factory.Destination.ResponseBody = "";

        var response = await client.GetAsync(new Uri("/api/posts", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync(new Uri("/bff/user", UriKind.Relative))).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task ApiAnswers403_IsPassedThrough_AndKeepsTheSession()
    {
        var client = await LoggedInClientAsync();
        _factory.Destination.StatusCode = HttpStatusCode.Forbidden;
        _factory.Destination.ResponseBody = """{"status":403,"detail":"Blocked users cannot create posts."}""";

        var response = await client.PostAsJsonAsync(new Uri("/api/posts", UriKind.Relative), new { content = "Hi" });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Blocked users cannot create posts.");
        (await client.GetAsync(new Uri("/bff/user", UriKind.Relative))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PathThatOnlyStartsLikePosts_IsNotProxied()
    {
        var client = await LoggedInClientAsync();

        var response = await client.GetAsync(new Uri("/api/postsx", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _factory.Destination.Requests.ShouldBeEmpty();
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
