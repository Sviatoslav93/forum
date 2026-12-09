using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Forum.Identity.Api.Db;

// Used by `dotnet ef` instead of booting the host, so migrations don't need the app's runtime
// settings (signing certificates, clients). Generating migrations needs no database at all.
public class ForumIdentityDbContextFactory : IDesignTimeDbContextFactory<ForumIdentityDbContext>
{
    public ForumIdentityDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ForumIdentityDbContext>()
            .UseNpgsql(npgsql => npgsql.EnableRetryOnFailure())
            .UseOpenIddict()
            .Options;

        return new ForumIdentityDbContext(options);
    }
}
