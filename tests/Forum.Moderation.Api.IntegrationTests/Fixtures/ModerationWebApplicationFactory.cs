using Forum.Contracts.Discussions;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Infrastructure.Assessors;
using Forum.Moderation.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Forum.Moderation.Api.IntegrationTests.Fixtures;

// The real service against a fresh database. Tokens come from TestTokens instead of the identity server.
// Given an assessor, AI assessment is on and that assessor stands in for the language model.
public sealed class ModerationWebApplicationFactory(string containerConnectionString, IReportAssessor? assessor = null)
    : ForumApiFactory<Program, ModerationDbContext>(
        containerConnectionString,
        DbSetup.ConnectionStringName,
        "moderation_test"
    )
{
    /// <summary>A post by this author, as Moderation learns about it: through PostCreated.</summary>
    public async Task<Guid> PostByAsync(Guid authorId, string content = "Buy cheap pills", string? authorName = null)
    {
        var postId = Guid.CreateVersion7();
        var now = DateTimeOffset.UtcNow;
        await DeliverAsync(new PostCreated(Guid.CreateVersion7(), now, postId, authorId, content, now, authorName));
        return postId;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        if (assessor is null)
        {
            return;
        }

        builder.UseSetting("Moderation:Assessment:Enabled", "true");
        // Never connected to: the assessor below replaces the language model.
        builder.UseSetting(
            $"ConnectionStrings:{AssessorSetup.ConnectionStringName}",
            "Endpoint=http://localhost:11434;Model=test"
        );
        builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton(assessor)));
    }
}
