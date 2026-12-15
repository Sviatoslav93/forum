using System.Net;
using System.Net.Http.Json;
using Forum.Bff.Auth;
using Forum.Bff.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Forum.Bff.IntegrationTests;

[Collection(RedisCollection.Name)]
public sealed class BffTests(RedisFixture redis) : IDisposable
{
    private const string Email = "alice@forum.test";

    private readonly BffWebApplicationFactory _factory = new(redis.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("GET", "/bff/user")]
    [InlineData("POST", "/bff/logout")]
    [InlineData("GET", "/api/anything")]
    [InlineData("POST", "/api/anything")]
    public async Task Request_WithoutCsrfHeader_IsRejected(string method, string path)
    {
        var client = _factory.CreateNavigatingClient();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("X-CSRF");
    }

    [Fact]
    public async Task Request_WithoutCsrfHeader_IsRejected_EvenWithASession()
    {
        var client = await LoggedInClientAsync();
        client.DefaultRequestHeaders.Remove(BffAuth.CsrfHeaderName);

        var response = await client.GetAsync(new Uri("/bff/user", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task User_WhenAnonymous_Returns401()
    {
        var response = await _factory.CreateBffClient().GetAsync(new Uri("/bff/user", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/api/nothing-here")]
    [InlineData("/bff/nothing-here")]
    public async Task UnknownApiOrBffPath_Returns404_NotTheSpa(string path)
    {
        var client = await LoggedInClientAsync();

        var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Login_RedirectsToTheIdentityProvider_WithPkce_AndNeedsNoCsrfHeader()
    {
        var client = _factory.CreateNavigatingClient();

        var response = await client.GetAsync(new Uri("/bff/login?returnUrl=/posts", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location!.ToString();
        location.ShouldStartWith(BffWebApplicationFactory.AuthorizationEndpoint + "?");
        location.ShouldContain($"client_id={BffWebApplicationFactory.ClientId}");
        location.ShouldContain("response_type=code");
        location.ShouldContain("code_challenge_method=S256");
        location.ShouldContain("redirect_uri=http%3A%2F%2Flocalhost%2Fsignin-oidc");
        location.ShouldNotContain("prompt=");
    }

    [Fact]
    public async Task Register_OpensTheIdentityProvidersRegistrationPage()
    {
        var client = _factory.CreateNavigatingClient();

        var response = await client.GetAsync(new Uri("/bff/register", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location!.ToString();
        location.ShouldStartWith(BffWebApplicationFactory.AuthorizationEndpoint + "?");
        location.ShouldContain("prompt=create");
    }

    [Theory]
    [InlineData("/signin-oidc?error=access_denied")]
    [InlineData("/signin-oidc?code=abc&state=not-a-valid-state")]
    public async Task FailedSignInCallback_RedirectsToTheLoginPage_NotA500(string callback)
    {
        var client = _factory.CreateNavigatingClient();

        var response = await client.GetAsync(new Uri(callback, UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldBe("/login?error=signin");
    }

    [Theory]
    [InlineData("/bff/login")]
    [InlineData("/bff/register")]
    public async Task SignIn_WithLocalReturnUrl_IsAccepted(string path)
    {
        var client = _factory.CreateNavigatingClient();

        var response = await client.GetAsync(
            new Uri($"{path}?returnUrl={Uri.EscapeDataString("/posts/3?tab=reports")}", UriKind.Relative)
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData("http://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("/\t/evil.example/")]
    [InlineData("/\r\n/evil.example/")]
    [InlineData("evil.example")]
    public async Task SignIn_WithReturnUrlToAnotherSite_IsRejected(string returnUrl)
    {
        var client = _factory.CreateNavigatingClient();

        foreach (var path in new[] { "/bff/login", "/bff/register" })
        {
            var response = await client.GetAsync(
                new Uri($"{path}?returnUrl={Uri.EscapeDataString(returnUrl)}", UriKind.Relative)
            );

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, path);
        }
    }

    [Fact]
    public async Task Session_IsAnHttpOnlyStrictCookie_AndUserInfoHidesTheTokens()
    {
        var client = _factory.CreateBffClient();

        var signIn = await client.GetAsync(
            new Uri($"{BffWebApplicationFactory.TestSignInPath}?email={Email}", UriKind.Relative)
        );

        var setCookie = signIn.Headers.GetValues("Set-Cookie").Single();
        setCookie.ShouldStartWith($"{BffAuth.SessionCookieName}=");
        setCookie.ShouldContain("httponly");
        setCookie.ShouldContain("samesite=strict");

        var response = await client.GetAsync(new Uri("/bff/user", UriKind.Relative));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain(BffWebApplicationFactory.AccessTokenFor(Email));
        body.ShouldNotContain(BffWebApplicationFactory.IdTokenFor(Email));
        var user = (await response.Content.ReadFromJsonAsync<UserInfoResponse>())!;
        user.Email.ShouldBe(Email);
        user.Id.ShouldBe(BffWebApplicationFactory.UserIdFor(Email));
    }

    [Fact]
    public async Task Logout_EndsTheSession_AndReturnsTheProvidersLogoutUrl()
    {
        var client = await LoggedInClientAsync();

        var response = await client.PostAsync(new Uri("/bff/logout", UriKind.Relative), content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var logoutUrl = (await response.Content.ReadFromJsonAsync<LogoutResponse>())!.LogoutUrl!;
        logoutUrl.ShouldStartWith(BffWebApplicationFactory.EndSessionEndpoint + "?");
        var query = QueryHelpers.ParseQuery(new Uri(logoutUrl).Query);
        query["client_id"].ToString().ShouldBe(BffWebApplicationFactory.ClientId);
        query["id_token_hint"].ToString().ShouldBe(BffWebApplicationFactory.IdTokenFor(Email));
        query["post_logout_redirect_uri"].ToString().ShouldBe("http://localhost/");

        (await client.GetAsync(new Uri("/bff/user", UriKind.Relative))).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task Logout_WhenTheProviderIsUnreachable_StillEndsTheSession_WithoutA500()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                    options.ConfigurationManager = new UnreachableConfigurationManager()
                )
            )
        );
        var client = BffWebApplicationFactory.WithCsrfHeader(factory.CreateClient(new() { AllowAutoRedirect = false }));
        (
            await client.GetAsync(new Uri($"{BffWebApplicationFactory.TestSignInPath}?email={Email}", UriKind.Relative))
        ).EnsureSuccessStatusCode();

        var response = await client.PostAsync(new Uri("/bff/logout", UriKind.Relative), content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<LogoutResponse>())!.LogoutUrl.ShouldBeNull();
        (await client.GetAsync(new Uri("/bff/user", UriKind.Relative))).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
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

    private sealed class UnreachableConfigurationManager : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) =>
            throw new HttpRequestException("The identity provider is unreachable (test).");

        public void RequestRefresh() { }
    }
}
