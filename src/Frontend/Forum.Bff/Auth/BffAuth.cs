using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.StackExchangeRedis;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using StackExchange.Redis;

namespace Forum.Bff.Auth;

public static partial class BffAuth
{
    // Name the API access token is stored under in the session ticket (kept in Redis, see
    // DistributedCacheTicketStore). SaveTokens uses this name too.
    public const string AccessTokenName = "access_token";

    public const string IdTokenName = "id_token";

    public const string SessionCookieName = "forum.session";

    public const string CsrfHeaderName = "X-CSRF";

    // Connection string name of the Redis that holds the sessions and the Data Protection keys
    // (ConnectionStrings:redis, set by the AppHost).
    public const string SessionStoreConnectionName = "redis";

    private const string DataProtectionKeysKey = "forum:bff:data-protection-keys";

    // Users sign in at the identity provider (Forum.Identity.Api) with the authorization code
    // flow + PKCE. The BFF is a confidential client: it swaps the code for tokens itself and
    // keeps them in a server-side session in Redis. The session cookie carries only the
    // session's key, so the browser never sees a token, not even an encrypted one.
    // Settings: Auth:Authority (issuer URL), Auth:ClientId, Auth:ClientSecret, ConnectionStrings:redis.
    public static WebApplicationBuilder AddBffAuthentication(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var configuration = builder.Configuration;
        var authority = configuration["Auth:Authority"]
            ?? throw new InvalidOperationException("Auth:Authority not configured.");
        var clientId = configuration["Auth:ClientId"]
            ?? throw new InvalidOperationException("Auth:ClientId not configured.");
        var clientSecret = configuration["Auth:ClientSecret"]
            ?? throw new InvalidOperationException("Auth:ClientSecret not configured.");

        AddSessionStore(builder);

        builder
            .Services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                // Unauthenticated API calls get a 401 (cookie scheme, below), never a redirect
                // to the identity provider. Only /bff/login and /bff/register start a sign-in.
                options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                options.Cookie.Name = SessionCookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

                // Upper bound only: each sign-in sets ExpiresUtc to the access token's own
                // expiry, since there is no refresh yet to renew it with.
                options.ExpireTimeSpan = TimeSpan.FromHours(1);
                options.SlidingExpiration = false;

                // The SPA calls the BFF with fetch, so answer with status codes instead of
                // redirecting.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                options.Authority = authority;
                options.ClientId = clientId;
                options.ClientSecret = clientSecret;
                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();

                options.ResponseType = OpenIdConnectResponseType.Code;
                // Back to /signin-oidc with a GET (the default is a form POST), so the Lax
                // correlation cookies below arrive even when the provider is on another site.
                options.ResponseMode = OpenIdConnectResponseMode.Query;
                options.UsePkce = true;
                options.Scope.Add("email");
                options.SaveTokens = true;

                // Keep the provider's claim names ("sub", "email") as they are.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "email";

                // The provider redirects back with a top-level GET, which Lax cookies survive
                // even when it lives on another site. (The default, None, needs HTTPS.)
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.NonceCookie.SameSite = SameSiteMode.Lax;
                options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

                // The callback to /signin-oidc failed: the user cancelled, the provider returned an
                // error, or the correlation cookie is gone (e.g. a bookmarked provider page). Send
                // the browser back to the app's login page instead of showing a 500.
                options.Events.OnRemoteFailure = context =>
                {
                    LogSignInFailed(
                        context
                            .HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                            .CreateLogger(typeof(BffAuth)),
                        context.Failure
                    );

                    context.Response.Redirect(
                        SignInFailedUrl(context.Request.PathBase, context.Properties?.RedirectUri)
                    );
                    context.HandleResponse();
                    return Task.CompletedTask;
                };

                options.Events.OnTokenValidated = context =>
                {
                    // The session lasts as long as the access token it carries.
                    if (
                        int.TryParse(
                            context.TokenEndpointResponse?.ExpiresIn,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out var seconds
                        )
                    )
                    {
                        context.Properties!.ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(seconds);
                    }

                    context.Properties!.IsPersistent = false;
                    return Task.CompletedTask;
                };
            });

        builder.Services.AddAuthorization();
        return builder;
    }

    // Sessions and the Data Protection keys that encrypt the session and correlation cookies both
    // live in Redis, so any BFF instance, or one restarted, can read a cookie another one wrote.
    private static void AddSessionStore(WebApplicationBuilder builder)
    {
        builder.AddRedisDistributedCache(SessionStoreConnectionName);

        builder.Services.AddSingleton<ITicketStore, DistributedCacheTicketStore>();
        builder
            .Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<ITicketStore>((options, store) => options.SessionStore = store);

        builder.Services.AddDataProtection().SetApplicationName("forum-bff");
        builder
            .Services.AddOptions<KeyManagementOptions>()
            .Configure<IConnectionMultiplexer>(
                (options, redis) =>
                    options.XmlRepository = new RedisXmlRepository(() => redis.GetDatabase(), DataProtectionKeysKey)
            );
    }

    // The client's login page, which shows a "try again" button. Its returnUrl is app-relative
    // ("posts/3"), unlike the site path the sign-in started with ("/posts/3").
    internal static string SignInFailedUrl(PathString pathBase, string? redirectUri)
    {
        var url = $"{pathBase}/login?error=signin";
        var returnUrl =
            redirectUri is not null && BffAuthEndpoints.IsLocalUrl(redirectUri) ? redirectUri.TrimStart('/') : "";
        return returnUrl.Length > 0 ? $"{url}&returnUrl={Uri.EscapeDataString(returnUrl)}" : url;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in callback failed.")]
    private static partial void LogSignInFailed(ILogger logger, Exception? exception);
}
