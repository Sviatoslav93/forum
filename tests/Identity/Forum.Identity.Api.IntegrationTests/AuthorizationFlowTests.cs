using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Forum.Identity.Api.IntegrationTests.Fixtures;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Forum.Identity.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class AuthorizationFlowTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private const string Password = "correct-horse";

    private IdentityWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new IdentityWebApplicationFactory(postgres.Container.GetConnectionString());
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    private OidcBrowser NewBrowser() => new(_factory.CreateBrowser());

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Discovery_document_advertises_code_flow_with_pkce_and_registration()
    {
        var discovery = await NewBrowser()
            .Client.GetFromJsonAsync<JsonElement>(new Uri("/.well-known/openid-configuration", UriKind.Relative));

        discovery.GetProperty("authorization_endpoint").GetString().ShouldEndWith("/connect/authorize");
        discovery.GetProperty("token_endpoint").GetString().ShouldEndWith("/connect/token");
        discovery.GetProperty("end_session_endpoint").GetString().ShouldEndWith("/connect/endsession");
        discovery.Strings("response_types_supported").ShouldBe(["code"]);
        // S256 only: "plain" sends the verifier itself as the challenge, so PKCE then protects nothing.
        discovery.Strings("code_challenge_methods_supported").ShouldBe(["S256"]);
        discovery.Strings("scopes_supported").ShouldContain("email");
        discovery.Strings("prompt_values_supported").ShouldContain("create");
    }

    [Fact]
    public async Task Authorize_without_a_session_shows_the_login_page()
    {
        var browser = NewBrowser();

        var response = await browser.GetAsync(browser.AuthorizeUrl());

        var location = OidcBrowser.Location(response);
        location.ShouldStartWith("/Account/Login?ReturnUrl=");
        Uri.UnescapeDataString(location).ShouldContain("/connect/authorize?");
    }

    [Fact]
    public async Task Authorize_with_prompt_create_shows_the_register_page_and_drops_the_prompt()
    {
        var browser = NewBrowser();

        var response = await browser.GetAsync(browser.AuthorizeUrl(prompt: "create"));

        var location = OidcBrowser.Location(response);
        location.ShouldStartWith("/Account/Register?ReturnUrl=");
        Uri.UnescapeDataString(location).ShouldNotContain("prompt=");
    }

    [Fact]
    public async Task Authorize_without_pkce_is_rejected()
    {
        var browser = NewBrowser();

        var response = await browser.GetAsync(browser.AuthorizeUrl(withPkce: false));

        // OpenIddict answers itself instead of redirecting back to the client.
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("error:invalid_request");
        body.ShouldContain("code_challenge");
    }

    [Fact]
    public async Task Authorize_with_plain_pkce_is_rejected()
    {
        var browser = NewBrowser();
        var url = browser.AuthorizeUrl().Replace("code_challenge_method=S256", "code_challenge_method=plain");

        var response = await browser.GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("error:invalid_request");
        body.ShouldContain("code_challenge_method");
    }

    [Fact]
    public async Task Register_then_token_exchange_issues_tokens_the_apis_accept()
    {
        var browser = NewBrowser();
        var email = NewEmail();

        var code = await browser.RegisterAndGetCodeAsync(email, Password);
        var tokens = await browser.RedeemTokensAsync(code);

        var user = await _factory.FindUserAsync(email);
        user.ShouldNotBeNull();
        // One hour, give or take the second it took to get here.
        tokens.ExpiresIn.ShouldBeInRange(3590, 3600);

        // Validated the way the APIs will: issuer and keys from discovery, audience forum-api.
        var discovery = await browser.Client.GetFromJsonAsync<JsonElement>(
            new Uri("/.well-known/openid-configuration", UriKind.Relative)
        );
        var issuer = discovery.GetProperty("issuer").GetString()!;
        var jwks = new JsonWebKeySet(
            await browser.Client.GetStringAsync(new Uri(discovery.GetProperty("jwks_uri").GetString()!))
        );
        var parameters = new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = IdentityWebApplicationFactory.ApiAudience,
            IssuerSigningKeys = jwks.GetSigningKeys(),
        };

        var handler = new JsonWebTokenHandler();
        var access = await handler.ValidateTokenAsync(tokens.AccessToken, parameters);
        access.IsValid.ShouldBeTrue(access.Exception?.Message);
        access.Claims["sub"].ShouldBe(user.Id);
        access.Claims["email"].ShouldBe(email);

        // The BFF names the user by the ID token's email claim.
        var id = handler.ReadJsonWebToken(tokens.IdToken);
        id.Subject.ShouldBe(user.Id);
        id.GetClaim("email").Value.ShouldBe(email);
        id.Audiences.ShouldContain(IdentityWebApplicationFactory.ClientId);
    }

    [Fact]
    public async Task Token_exchange_with_wrong_client_secret_is_rejected()
    {
        var browser = NewBrowser();
        var code = await browser.RegisterAndGetCodeAsync(NewEmail(), Password);

        var response = await browser.RedeemAsync(code, clientSecret: "wrong");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("error")
            .GetString()
            .ShouldBe("invalid_client");
    }

    [Fact]
    public async Task Token_exchange_for_a_user_blocked_after_the_code_was_issued_is_rejected()
    {
        var browser = NewBrowser();
        var email = NewEmail();
        var code = await browser.RegisterAndGetCodeAsync(email, Password);

        await _factory.BlockAsync(email);
        var response = await browser.RedeemAsync(code);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("error")
            .GetString()
            .ShouldBe("invalid_grant");
    }

    [Fact]
    public async Task Authorize_for_a_blocked_user_with_a_session_is_denied()
    {
        var browser = NewBrowser();
        var email = NewEmail();
        await browser.RegisterAndGetCodeAsync(email, Password);

        // The identity server's session cookie is still there; the block must win.
        await _factory.BlockAsync(email);
        var response = await browser.GetAsync(browser.AuthorizeUrl());

        var location = new Uri(OidcBrowser.Location(response));
        location.GetLeftPart(UriPartial.Path).ShouldBe(IdentityWebApplicationFactory.RedirectUri);
        location.Query.ShouldContain("error=access_denied");
        location.Query.ShouldNotContain("code=");
    }

    [Fact]
    public async Task Denying_a_blocked_user_ends_their_session_so_someone_else_can_sign_in()
    {
        var blocked = NewEmail();
        var browser = NewBrowser();
        await browser.RegisterAndGetCodeAsync(blocked, Password);
        await _factory.BlockAsync(blocked);
        (await browser.GetAsync(browser.AuthorizeUrl())).Headers.Location!.Query.ShouldContain("error=access_denied");

        // Without ending the session, every later attempt in this browser would be denied again
        // without ever showing the login page.
        var next = await browser.GetAsync(browser.AuthorizeUrl());
        var loginPage = OidcBrowser.Location(next);
        loginPage.ShouldStartWith("/Account/Login?ReturnUrl=");

        var other = NewEmail();
        await NewBrowser().RegisterAndGetCodeAsync(other, Password);
        var signedIn = await browser.LoginAsync(loginPage, other, Password);
        var code = browser.CodeFrom(await browser.GetAsync(OidcBrowser.Location(signedIn)));
        (await browser.RedeemTokensAsync(code)).AccessToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Blocked_user_cannot_sign_in_with_the_password()
    {
        var email = NewEmail();
        await NewBrowser().RegisterAndGetCodeAsync(email, Password);
        await _factory.BlockAsync(email);

        var browser = NewBrowser();
        var loginPage = OidcBrowser.Location(await browser.GetAsync(browser.AuthorizeUrl()));
        var response = await browser.LoginAsync(loginPage, email, Password);

        // Same message as a wrong password: the page doesn't reveal which accounts exist.
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Invalid email or password.");
    }

    [Fact]
    public async Task Failed_logins_by_someone_else_do_not_cut_off_a_signed_in_user()
    {
        var email = NewEmail();
        var user = NewBrowser();
        await user.RegisterAndGetCodeAsync(email, Password);

        // An attacker who knows the email trips the brute-force lockout.
        var attacker = NewBrowser();
        var loginPage = OidcBrowser.Location(await attacker.GetAsync(attacker.AuthorizeUrl()));
        for (var i = 0; i < 6; i++)
        {
            await attacker.LoginAsync(loginPage, email, "not-the-password");
        }

        (await _factory.IsLockedOutAsync(email)).ShouldBeTrue();

        // The user's session still gets codes, and the codes still get tokens: a temporary
        // lockout only guards the password page. Only a block cuts the user off.
        var code = user.CodeFrom(await user.GetAsync(user.AuthorizeUrl()));
        (await user.RedeemTokensAsync(code)).AccessToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Existing_user_signs_in_and_gets_a_code()
    {
        var email = NewEmail();
        await NewBrowser().RegisterAndGetCodeAsync(email, Password);

        var browser = NewBrowser();
        var loginPage = OidcBrowser.Location(await browser.GetAsync(browser.AuthorizeUrl()));

        var wrong = await browser.LoginAsync(loginPage, email, "not-the-password");
        wrong.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await wrong.Content.ReadAsStringAsync()).ShouldContain("Invalid email or password.");

        var signedIn = await browser.LoginAsync(loginPage, email, Password);
        var code = browser.CodeFrom(await browser.GetAsync(OidcBrowser.Location(signedIn)));
        (await browser.RedeemTokensAsync(code)).AccessToken.ShouldNotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("alice@forum.test")]
    [InlineData("frank@forum.test")]
    public async Task Demo_users_are_seeded_and_sign_in_with_the_dev_password(string email)
    {
        var browser = NewBrowser();
        var loginPage = OidcBrowser.Location(await browser.GetAsync(browser.AuthorizeUrl()));

        var signedIn = await browser.LoginAsync(loginPage, email, "forum-demo");

        var code = browser.CodeFrom(await browser.GetAsync(OidcBrowser.Location(signedIn)));
        (await browser.RedeemTokensAsync(code)).AccessToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Register_rejects_a_short_password()
    {
        var browser = NewBrowser();
        var email = NewEmail();
        var registerPage = OidcBrowser.Location(await browser.GetAsync(browser.AuthorizeUrl(prompt: "create")));

        var response = await browser.RegisterAsync(registerPage, email, "short");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("at least 8 characters");
        (await _factory.FindUserAsync(email)).ShouldBeNull();
    }

    [Fact]
    public async Task Register_rejects_a_taken_email()
    {
        var email = NewEmail();
        await NewBrowser().RegisterAndGetCodeAsync(email, Password);

        var browser = NewBrowser();
        var registerPage = OidcBrowser.Location(await browser.GetAsync(browser.AuthorizeUrl(prompt: "create")));
        var response = await browser.RegisterAsync(registerPage, email, Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("is already taken");
    }

    [Fact]
    public async Task End_session_signs_out_and_returns_to_the_client()
    {
        var browser = NewBrowser();
        var code = await browser.RegisterAndGetCodeAsync(NewEmail(), Password);
        var tokens = await browser.RedeemTokensAsync(code);

        // The same URL the BFF's POST /bff/logout hands to the client.
        var response = await browser.GetAsync(
            "/connect/endsession"
                + $"?client_id={IdentityWebApplicationFactory.ClientId}"
                + $"&post_logout_redirect_uri={Uri.EscapeDataString(IdentityWebApplicationFactory.PostLogoutRedirectUri)}"
                + $"&id_token_hint={tokens.IdToken}"
        );

        OidcBrowser.Location(response).ShouldBe(IdentityWebApplicationFactory.PostLogoutRedirectUri);

        // The identity server's session is gone: the next sign-in asks for the password again.
        var again = await browser.GetAsync(browser.AuthorizeUrl());
        OidcBrowser.Location(again).ShouldStartWith("/Account/Login");
    }
}
