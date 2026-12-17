using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Forum.Bff.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Yarp.ReverseProxy.Forwarder;

namespace Forum.Bff.IntegrationTests.Fixtures;

// redisConnectionString: the Redis that holds the session tickets (see RedisFixture).
public sealed class BffWebApplicationFactory(string redisConnectionString) : WebApplicationFactory<Program>
{
    public const string ClientId = "forum-bff";

    // Fake identity provider endpoints; nothing listens there, tests only check redirects to them.
    public const string Issuer = "http://identity.test/";
    public const string AuthorizationEndpoint = "http://identity.test/connect/authorize";
    public const string EndSessionEndpoint = "http://identity.test/connect/endsession";

    // Signs the browser in directly, as if it had come back from the identity provider.
    public const string TestSignInPath = "/test/signin";

    // Every proxied API (Discussions, ...) answers from here, never from the network.
    public FakeDestination Destination { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Auth:Authority", Issuer);
        builder.UseSetting("Auth:ClientSecret", "test-secret");
        builder.UseSetting($"ConnectionStrings:{BffAuth.SessionStoreConnectionName}", redisConnectionString);

        builder.ConfigureTestServices(services =>
        {
            // Known provider metadata, so nothing is downloaded from Auth:Authority.
            services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration
                {
                    Issuer = Issuer,
                    AuthorizationEndpoint = AuthorizationEndpoint,
                    EndSessionEndpoint = EndSessionEndpoint,
                };
                options.Configuration = configuration;
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
                    configuration
                );
            });

            services.AddSingleton<IStartupFilter, TestSignInStartupFilter>();
            services.AddSingleton<IForwarderHttpClientFactory>(Destination);
        });
    }

    // An HttpClient that behaves like the Angular client: sends the CSRF header and keeps cookies.
    public HttpClient CreateBffClient() => WithCsrfHeader(CreateNavigatingClient());

    // A browser navigation: no CSRF header, redirects are not followed.
    public HttpClient CreateNavigatingClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public static HttpClient WithCsrfHeader(HttpClient client)
    {
        client.DefaultRequestHeaders.Add(BffAuth.CsrfHeaderName, "1");
        return client;
    }

    public static string AccessTokenFor(string email) => $"access-token-for-{email}";

    public static string IdTokenFor(string email) => $"id-token-for-{email}";

    // A stable user ID per email, as the identity provider's "sub" claim.
    public static string UserIdFor(string email) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(email)).AsSpan(0, 16)).ToString();

    // GET /test/signin?email=... creates the same session cookie the OpenID Connect sign-in
    // does: the email as the user's name and the tokens stored in the session (in Redis).
    private sealed class TestSignInStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                // MapWhen, not Map: Map would set PathBase, and the cookie would get Path=/test/signin.
                app.MapWhen(
                    context => context.Request.Path == TestSignInPath,
                    signIn =>
                        signIn.Run(async context =>
                        {
                            var email = context.Request.Query["email"].ToString();
                            var identity = new ClaimsIdentity(
                                [new Claim("sub", UserIdFor(email)), new Claim("email", email)],
                                "test",
                                nameType: "email",
                                roleType: "role"
                            );
                            var properties = new AuthenticationProperties
                            {
                                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1),
                            };
                            properties.StoreTokens([
                                new AuthenticationToken
                                {
                                    Name = BffAuth.AccessTokenName,
                                    Value = AccessTokenFor(email),
                                },
                                new AuthenticationToken { Name = BffAuth.IdTokenName, Value = IdTokenFor(email) },
                            ]);
                            await context.SignInAsync(
                                CookieAuthenticationDefaults.AuthenticationScheme,
                                new ClaimsPrincipal(identity),
                                properties
                            );
                        })
                );
                next(app);
            };
    }
}
