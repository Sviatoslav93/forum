using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Forum.BuildingBlocks.Api.Auth;

public static class ForumAuthentication
{
    // Access tokens from the identity server (Forum.Identity.Api), forwarded by the BFF as a bearer token.
    // They are signed but not encrypted: validated against the keys the authority publishes.
    // Settings: Auth:Authority (the identity server's URL), Auth:Audience (forum-api).
    public static WebApplicationBuilder AddForumAuthentication(this WebApplicationBuilder builder)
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
                options.TokenValidationParameters.NameClaimType = ForumClaims.NameClaim;
            });

        builder.Services.AddAuthorization();
        return builder;
    }
}
