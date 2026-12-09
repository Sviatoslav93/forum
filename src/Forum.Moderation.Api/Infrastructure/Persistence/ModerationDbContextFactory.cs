using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

// Used by `dotnet ef` instead of booting the host. Generating migrations needs no database at all.
public sealed class ModerationDbContextFactory : IDesignTimeDbContextFactory<ModerationDbContext>
{
    public ModerationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ModerationDbContext>()
            .UseNpgsql(npgsql => npgsql.EnableRetryOnFailure())
            .Options;

        return new ModerationDbContext(options);
    }
}
