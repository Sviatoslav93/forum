using Forum.BuildingBlocks.Application;

namespace Forum.Discussions.Api.Features.CountMyPosts;

/// <summary>How many posts the caller has published.</summary>
public sealed record CountMyPostsQuery(Guid AuthorId) : IQuery<MyPostCount>;

public sealed record MyPostCount(int Count);
