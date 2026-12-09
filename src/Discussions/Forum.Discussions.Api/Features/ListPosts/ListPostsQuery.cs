using Forum.BuildingBlocks.Application;

namespace Forum.Discussions.Api.Features.ListPosts;

/// <summary>
/// One page of posts, newest first. <paramref name="Before"/> is the previous page's
/// <see cref="PostsPage.NextCursor"/>, or null for the first page.
/// </summary>
public sealed record ListPostsQuery(int Limit, Guid? Before) : IQuery<PostsPage>
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;
}

/// <summary><paramref name="NextCursor"/> is null on the last page.</summary>
public sealed record PostsPage(IReadOnlyList<PostSummary> Items, Guid? NextCursor);

public sealed record PostSummary(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTimeOffset CreatedAt);
