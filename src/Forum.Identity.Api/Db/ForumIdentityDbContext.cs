using Forum.BuildingBlocks.Messaging;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Forum.Identity.Api.Db;

// Accounts (ASP.NET Core Identity tables), OpenIddict's clients, authorizations and tokens, and the outbox
// and inbox of integration events. The OpenIddict entities are added by UseOpenIddict() on the options.
public class ForumIdentityDbContext(DbContextOptions<ForumIdentityDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyMessaging();
    }
}
