using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Forum.Identity.Api.Db;

// Accounts (ASP.NET Core Identity tables) and OpenIddict's clients, authorizations and tokens.
// The OpenIddict entities are added by UseOpenIddict() on the options, not here.
public class ForumIdentityDbContext(DbContextOptions<ForumIdentityDbContext> options)
    : IdentityDbContext<IdentityUser>(options);
