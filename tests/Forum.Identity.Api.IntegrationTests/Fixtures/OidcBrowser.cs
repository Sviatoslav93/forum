using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.IdentityModel.Tokens;

namespace Forum.Identity.Api.IntegrationTests.Fixtures;

// Plays the browser and the BFF through the authorization code flow + PKCE, one redirect at a time.
public sealed partial class OidcBrowser(HttpClient client)
{
    public HttpClient Client { get; } = client;

    public string CodeVerifier { get; } = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    public string State { get; } = Guid.NewGuid().ToString("N");

    public string AuthorizeUrl(string? prompt = null, bool withPkce = true)
    {
        var parameters = new Dictionary<string, string>
        {
            ["client_id"] = IdentityWebApplicationFactory.ClientId,
            ["redirect_uri"] = IdentityWebApplicationFactory.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid profile email",
            ["state"] = State,
        };
        if (withPkce)
        {
            parameters["code_challenge"] = Base64UrlEncoder.Encode(
                SHA256.HashData(Encoding.ASCII.GetBytes(CodeVerifier))
            );
            parameters["code_challenge_method"] = "S256";
        }

        if (prompt is not null)
        {
            parameters["prompt"] = prompt;
        }

        return "/connect/authorize?"
            + string.Join("&", parameters.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
    }

    public async Task<HttpResponseMessage> GetAsync(string url) => await Client.GetAsync(url);

    // Loads a page's form and posts it back with the antiforgery token it carries.
    public async Task<HttpResponseMessage> SubmitFormAsync(string pageUrl, Dictionary<string, string> fields)
    {
        var page = await Client.GetStringAsync(pageUrl);
        var token = AntiforgeryToken().Match(page);
        if (!token.Success)
        {
            throw new InvalidOperationException($"No antiforgery token on {pageUrl}.");
        }

        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        return await Client.PostAsync(pageUrl, new FormUrlEncodedContent(fields));
    }

    public Task<HttpResponseMessage> RegisterAsync(string pageUrl, string email, string password) =>
        SubmitFormAsync(
            pageUrl,
            new()
            {
                ["Input.Email"] = email,
                ["Input.Password"] = password,
                ["Input.ConfirmPassword"] = password,
                ["ReturnUrl"] = ReturnUrlOf(pageUrl),
            }
        );

    public Task<HttpResponseMessage> LoginAsync(string pageUrl, string email, string password) =>
        SubmitFormAsync(
            pageUrl,
            new()
            {
                ["Input.Email"] = email,
                ["Input.Password"] = password,
                ["ReturnUrl"] = ReturnUrlOf(pageUrl),
            }
        );

    // Registration from /bff/register: authorize with prompt=create, register, back to authorize,
    // which redirects to the client with a code.
    public async Task<string> RegisterAndGetCodeAsync(string email, string password)
    {
        var toRegister = await GetAsync(AuthorizeUrl(prompt: "create"));
        var registered = await RegisterAsync(Location(toRegister), email, password);
        registered.StatusCode.ShouldBe(HttpStatusCode.Redirect, await registered.Content.ReadAsStringAsync());
        var toClient = await GetAsync(Location(registered));
        return CodeFrom(toClient);
    }

    public string CodeFrom(HttpResponseMessage response)
    {
        var location = new Uri(Location(response));
        location.GetLeftPart(UriPartial.Path).ShouldBe(IdentityWebApplicationFactory.RedirectUri);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(location.Query);
        query["state"].ToString().ShouldBe(State);
        return query.TryGetValue("code", out var code)
            ? code.ToString()
            : throw new InvalidOperationException($"No code in {location}.");
    }

    public async Task<HttpResponseMessage> RedeemAsync(
        string code,
        string clientSecret = IdentityWebApplicationFactory.ClientSecret
    ) =>
        await Client.PostAsync(
            "/connect/token",
            new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["redirect_uri"] = IdentityWebApplicationFactory.RedirectUri,
                    ["code_verifier"] = CodeVerifier,
                    ["client_id"] = IdentityWebApplicationFactory.ClientId,
                    ["client_secret"] = clientSecret,
                }
            )
        );

    public async Task<TokenResponse> RedeemTokensAsync(string code)
    {
        var response = await RedeemAsync(code);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    public static string Location(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return response.Headers.Location!.OriginalString;
    }

    private static string ReturnUrlOf(string pageUrl) =>
        Microsoft
            .AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(new Uri("http://localhost"), pageUrl).Query)[
                "ReturnUrl"
            ]
            .ToString();

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}

public sealed record TokenResponse(
    [property: System.Text.Json.Serialization.JsonPropertyName("access_token")] string AccessToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("id_token")] string IdToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")] int ExpiresIn
);

public static class JsonExtensions
{
    public static IEnumerable<string> Strings(this JsonElement element, string property) =>
        element.GetProperty(property).EnumerateArray().Select(x => x.GetString()!);
}
