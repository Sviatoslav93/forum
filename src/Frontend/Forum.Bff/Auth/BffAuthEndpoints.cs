using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Forum.Bff.Auth;

// Sign-in for the SPA. Login and registration happen on the identity provider's own pages:
// the browser navigates to /bff/login or /bff/register, the BFF redirects it there, and the
// OpenID Connect handler (/signin-oidc) finishes the sign-in when it comes back.
public static partial class BffAuthEndpoints
{
    public static WebApplication MapBffAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/bff");

        // Plain browser navigations (no X-CSRF header; see CsrfHeaderMiddleware).
        group.MapGet("/login", (string? returnUrl) => Challenge(returnUrl, prompt: null));
        group.MapGet("/register", (string? returnUrl) => Challenge(returnUrl, prompt: "create"));

        group.MapPost("/logout", LogoutAsync);
        // Cast to Delegate: a handler taking only HttpContext would otherwise bind as a plain
        // RequestDelegate, and its IResult would never be written to the response.
        group.MapGet("/user", (Delegate)GetUserAsync).RequireAuthorization();

        return app;
    }

    // Paths the browser may be sent back to after signing in. Same rules as ASP.NET Core's
    // local-URL check: browsers drop control characters, so "/\t/evil.example" would become
    // "//evil.example", another site.
    internal static bool IsLocalUrl(string url) =>
        url.StartsWith('/')
        && !url.StartsWith("//", StringComparison.Ordinal)
        && !url.StartsWith("/\\", StringComparison.Ordinal)
        && !url.Any(char.IsControl);

    private static IResult Challenge(string? returnUrl, string? prompt)
    {
        returnUrl = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
        if (!IsLocalUrl(returnUrl))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: "returnUrl must be a path on this site."
            );
        }

        // prompt=create asks the provider to open its registration page instead of the login page.
        var properties = new OpenIdConnectChallengeProperties { RedirectUri = returnUrl, Prompt = prompt };
        return Results.Challenge(properties, [OpenIdConnectDefaults.AuthenticationScheme]);
    }

    // Ends the BFF session and returns the provider's logout URL, which the client navigates
    // to so the provider ends its own session too (a fetch call can't follow that redirect).
    // If the provider's metadata can't be loaded, only the BFF session ends (LogoutUrl is null):
    // the client then shows its login button rather than letting the provider sign it back in.
    private static async Task<IResult> LogoutAsync(
        HttpContext httpContext,
        IOptionsMonitor<OpenIdConnectOptions> oidcOptions,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken
    )
    {
        var idToken = await httpContext.GetTokenAsync(BffAuth.IdTokenName);
        var options = oidcOptions.Get(OpenIdConnectDefaults.AuthenticationScheme);

        string? endSessionEndpoint = null;
        try
        {
            var configuration = await options.ConfigurationManager!.GetConfigurationAsync(cancellationToken);
            endSessionEndpoint = configuration.EndSessionEndpoint;
        }
#pragma warning disable CA1031 // Any failure to reach the provider only means its session stays signed in.
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            LogMetadataUnavailable(loggerFactory.CreateLogger(typeof(BffAuthEndpoints)), ex);
        }

        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (string.IsNullOrEmpty(endSessionEndpoint))
        {
            return Results.Ok(new LogoutResponse(LogoutUrl: null));
        }

        var parameters = new Dictionary<string, string?>
        {
            ["client_id"] = options.ClientId,
            ["post_logout_redirect_uri"] = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}/",
        };
        if (!string.IsNullOrEmpty(idToken))
        {
            parameters["id_token_hint"] = idToken;
        }

        return Results.Ok(new LogoutResponse(QueryHelpers.AddQueryString(endSessionEndpoint, parameters)));
    }

    private static async Task<IResult> GetUserAsync(HttpContext httpContext)
    {
        var result = await httpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var id = result.Principal?.FindFirst("sub")?.Value ?? string.Empty;
        var email = result.Principal?.Identity?.Name ?? string.Empty;
        var expiresAt = result.Properties?.ExpiresUtc ?? DateTimeOffset.MinValue;
        return Results.Ok(new UserInfoResponse(id, email, expiresAt));
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Loading the identity provider's metadata failed; its session stays signed in."
    )]
    private static partial void LogMetadataUnavailable(ILogger logger, Exception exception);
}
