using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

// Used by `dotnet ef` instead of booting the host. Generating migrations needs no database at all.
public sealed class DiscussionsDbContextFactory : IDesignTimeDbContextFactory<DiscussionsDbContext>
{
    public DiscussionsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<DiscussionsDbContext>()
            .UseNpgsql(npgsql => npgsql.EnableRetryOnFailure())
            .Options;

        return new DiscussionsDbContext(options);
    }
}
