using System.Security.Cryptography.X509Certificates;
using Forum.Identity.Api.Db;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Forum.Identity.Api.Auth;

public static class OpenIddictSetup
{
    // The OpenID Connect server: authorization code flow + PKCE for the BFF (a confidential
    // client), nothing else. Access tokens are signed JWTs but not encrypted, so the APIs
    // validate them with plain AddJwtBearer against this server's published keys.
    // Settings: Identity:Issuer (optional; pin it when the public URL differs from the one the
    // apps use), Identity:SigningCertificate and Identity:EncryptionCertificate (base64 PFX,
    // required outside Development).
    public static WebApplicationBuilder AddForumOpenIddict(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        var environment = builder.Environment;

        builder
            .Services.AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<ForumIdentityDbContext>())
            .AddServer(options =>
            {
                options
                    .SetAuthorizationEndpointUris("connect/authorize")
                    .SetTokenEndpointUris("connect/token")
                    .SetEndSessionEndpointUris("connect/endsession");

                options.AllowAuthorizationCodeFlow().RequireProofKeyForCodeExchange();
                // S256 only. OpenIddict also accepts "plain" by default, where the challenge is the
                // verifier itself, so anyone who sees the authorization request can redeem the code.
                options.Configure(server => server.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));

                options.RegisterScopes(Scopes.Email, Scopes.Profile);
                // /bff/register sends prompt=create; the authorization endpoint shows the
                // registration page for it.
                options.RegisterPromptValues(PromptValues.Create);

                // No refresh tokens yet: the BFF session ends with this token.
                options.SetAccessTokenLifetime(TimeSpan.FromHours(1));
                options.DisableAccessTokenEncryption();

                if (configuration["Identity:Issuer"] is { Length: > 0 } issuer)
                {
                    options.SetIssuer(new Uri(issuer, UriKind.Absolute));
                }

                if (environment.IsDevelopment())
                {
                    // Self-signed, kept in the current user's certificate store, so tokens
                    // and sessions survive restarts.
                    options.AddDevelopmentSigningCertificate().AddDevelopmentEncryptionCertificate();
                }
                else
                {
                    options
                        .AddSigningCertificate(
                            LoadCertificate(configuration["Identity:SigningCertificate"], "Identity:SigningCertificate")
                        )
                        .AddEncryptionCertificate(
                            LoadCertificate(
                                configuration["Identity:EncryptionCertificate"],
                                "Identity:EncryptionCertificate"
                            )
                        );
                }

                var aspNetCore = options
                    .UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough()
                    .EnableEndSessionEndpointPassthrough();

                // Local runs use plain http, like the rest of the Aspire setup.
                if (environment.IsDevelopment())
                {
                    aspNetCore.DisableTransportSecurityRequirement();
                }
            });

        return builder;
    }

    // Certificates arrive as base64 PFX without a password. EphemeralKeySet keeps the private
    // key in memory, which works on hosts without a loaded user profile.
    private static X509Certificate2 LoadCertificate(string? value, string key)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException($"{key} not configured.");
        }

        return X509CertificateLoader.LoadPkcs12(
            Convert.FromBase64String(value),
            password: null,
            X509KeyStorageFlags.EphemeralKeySet
        );
    }
}
