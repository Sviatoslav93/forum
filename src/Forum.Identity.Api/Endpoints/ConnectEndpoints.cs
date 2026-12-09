using System.Security.Claims;
using Forum.Identity.Api.Auth;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Forum.Identity.Api.Endpoints;

// OpenIddict validates each request (client, redirect URI, PKCE, scopes) before passing it
// through to these handlers, which only decide who the user is and what goes in the tokens.
public static class ConnectEndpoints
{
    private const string OpenIddictScheme = OpenIddictServerAspNetCoreDefaults.AuthenticationScheme;

    public static IEndpointRouteBuilder MapConnectEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapMethods("/connect/authorize", [HttpMethods.Get, HttpMethods.Post], AuthorizeAsync);
        app.MapPost("/connect/token", ExchangeAsync);
        app.MapMethods("/connect/endsession", [HttpMethods.Get, HttpMethods.Post], EndSessionAsync);
        return app;
    }

    private static async Task<IResult> AuthorizeAsync(
        HttpContext context,
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager,
        IConfiguration configuration
    )
    {
        var request = context.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        // prompt=create (registration) always shows the page, even with a session.
        // The page returns here without the prompt, so the second pass issues the code.
        if (request.HasPromptValue(PromptValues.Create))
        {
            return Results.Redirect(
                $"/Account/Register?ReturnUrl={Uri.EscapeDataString(ReturnUrlWithoutPrompt(context))}"
            );
        }

        var result = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var user = result.Succeeded ? await userManager.GetUserAsync(result.Principal) : null;

        if (user is null || request.HasPromptValue(PromptValues.Login))
        {
            if (request.HasPromptValue(PromptValues.None))
            {
                return Error(Errors.LoginRequired, "The user is not signed in.");
            }

            return Results.Redirect(
                $"/Account/Login?ReturnUrl={Uri.EscapeDataString(ReturnUrlWithoutPrompt(context))}"
            );
        }

        // A session at this server can outlive a block: check on every authorization. End that
        // session too, or every later attempt in this browser is denied again without ever showing
        // the login page, and nobody else can sign in there until the browser is closed.
        if (!await IsAllowedToSignInAsync(user, userManager, signInManager))
        {
            await signInManager.SignOutAsync();
            return Error(Errors.AccessDenied, "The user is not allowed to sign in.");
        }

        var identity = await CreateIdentityAsync(userManager, user);
        identity.SetScopes(request.GetScopes());
        // The APIs only accept tokens for this audience.
        identity.SetResources(ApiAudience(configuration));
        identity.SetDestinations(GetDestinations);

        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictScheme);
    }

    private static async Task<IResult> ExchangeAsync(
        HttpContext context,
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager
    )
    {
        var request = context.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        if (!request.IsAuthorizationCodeGrantType())
        {
            return Error(Errors.UnsupportedGrantType, "The grant type is not supported.");
        }

        // The principal stored with the authorization code, with its scopes and resources.
        var result = await context.AuthenticateAsync(OpenIddictScheme);
        var userId = result.Principal?.GetClaim(Claims.Subject);
        var user = userId is null ? null : await userManager.FindByIdAsync(userId);

        // The user may have been deleted or blocked since the code was issued.
        if (user is null || !await IsAllowedToSignInAsync(user, userManager, signInManager))
        {
            return Error(Errors.InvalidGrant, "The user is no longer allowed to sign in.");
        }

        var identity = await CreateIdentityAsync(userManager, user);
        identity.SetScopes(result.Principal!.GetScopes());
        identity.SetResources(result.Principal!.GetResources());
        identity.SetDestinations(GetDestinations);

        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictScheme);
    }

    // OpenIddict has already checked post_logout_redirect_uri against the client's registered
    // ones; signing out of its scheme redirects there. No confirmation page: the BFF always
    // sends id_token_hint. Without a valid post_logout_redirect_uri it lands on the home page.
    // (Takes more than HttpContext on purpose: a (HttpContext) => Task<IResult> handler binds
    // as a RequestDelegate and its result is silently dropped.)
    private static async Task<IResult> EndSessionAsync(SignInManager<IdentityUser> signInManager)
    {
        await signInManager.SignOutAsync();
        return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" }, [OpenIddictScheme]);
    }

    // Both endpoints refuse a blocked user. The brute-force lockout from failed passwords is not
    // a block (see AccountBlock): it only stops the password page, not an existing session.
    private static async Task<bool> IsAllowedToSignInAsync(
        IdentityUser user,
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager
    ) => await signInManager.CanSignInAsync(user) && !await AccountBlock.IsBlockedAsync(userManager, user);

    // The user id is the token's "sub"; every service keys its data on it (UserId).
    private static async Task<ClaimsIdentity> CreateIdentityAsync(
        UserManager<IdentityUser> userManager,
        IdentityUser user
    )
    {
        var identity = new ClaimsIdentity(
            TokenValidationParameters.DefaultAuthenticationType,
            Claims.Name,
            Claims.Role
        );
        var email = await userManager.GetEmailAsync(user);
        identity
            .SetClaim(Claims.Subject, await userManager.GetUserIdAsync(user))
            .SetClaim(Claims.Email, email)
            .SetClaim(Claims.Name, email);
        return identity;
    }

    // Everything goes in the access token; the ID token (read by the BFF) gets email and name
    // only when the matching scope was granted. "sub" is always in both.
    private static IEnumerable<string> GetDestinations(Claim claim) =>
        claim.Type switch
        {
            Claims.Subject => [Destinations.AccessToken, Destinations.IdentityToken],
            Claims.Email when claim.Subject!.HasScope(Scopes.Email) =>
            [
                Destinations.AccessToken,
                Destinations.IdentityToken,
            ],
            Claims.Name when claim.Subject!.HasScope(Scopes.Profile) =>
            [
                Destinations.AccessToken,
                Destinations.IdentityToken,
            ],
            _ => [Destinations.AccessToken],
        };

    private static string ApiAudience(IConfiguration configuration) =>
        configuration["Identity:ApiAudience"]
        ?? throw new InvalidOperationException("Identity:ApiAudience not configured.");

    // This authorization request again (GET, even if it came as a form POST), minus prompt.
    private static string ReturnUrlWithoutPrompt(HttpContext context)
    {
        IEnumerable<KeyValuePair<string, StringValues>> parameters = context.Request.HasFormContentType
            ? context.Request.Form
            : context.Request.Query;

        return context.Request.PathBase
            + context.Request.Path
            + QueryString.Create(parameters.Where(p => p.Key != Parameters.Prompt));
    }

    private static IResult Error(string error, string description) =>
        Results.Forbid(
            new AuthenticationProperties(
                new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
                }
            ),
            [OpenIddictScheme]
        );
}
