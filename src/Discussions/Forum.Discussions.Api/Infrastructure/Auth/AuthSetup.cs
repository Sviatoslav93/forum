using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Forum.Discussions.Api.Infrastructure.Auth;

public static class AuthSetup
{
    // Access tokens from the identity server (Forum.Identity.Api), forwarded by the BFF as a bearer token.
    // They are signed but not encrypted: validated against the keys the authority publishes.
    // Settings: Auth:Authority (the identity server's URL), Auth:Audience (forum-api).
    public static WebApplicationBuilder AddDiscussionsAuthentication(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var configuration = builder.Configuration;
        var authority = configuration["Auth:Authority"]
            ?? throw new InvalidOperationException("Auth:Authority not configured.");
        var audience = configuration["Auth:Audience"]
            ?? throw new InvalidOperationException("Auth:Audience not configured.");

        builder
            .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();

                // Keep the provider's claim names ("sub", "name") as they are.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = CurrentUser.NameClaim;
            });

        builder.Services.AddAuthorization();
        return builder;
    }
}
