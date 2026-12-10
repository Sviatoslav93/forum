using Forum.BuildingBlocks.Domain;

namespace Forum.Discussions.Api.Domain.Posts;

/// <summary>A message an author publishes on the forum.</summary>
public sealed class Post : AggregateRoot<PostId>
{
    private Post(PostId id, UserId authorId, AuthorName authorName, PostContent content, DateTimeOffset createdAt)
        : base(id)
    {
        AuthorId = authorId;
        AuthorName = authorName;
        Content = content;
        CreatedAt = createdAt;
    }

    /// <summary>For EF Core materialization only.</summary>
    private Post() { }

    public UserId AuthorId { get; private set; }

    public AuthorName AuthorName { get; private set; } = null!;

    public PostContent Content { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    // Whether the author may post (not blocked) is checked by the caller, against the local copy of
    // Identity's blocks: the post itself has nothing to say about it.
    public static Post Create(UserId authorId, AuthorName authorName, PostContent content, DateTimeOffset now)
    {
        // Post times have microsecond precision, as stored: the post, its event and what is read back agree.
        var createdAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        var post = new Post(PostId.New(), authorId, authorName, content, createdAt);
        post.Raise(new PostCreated(post.Id, authorId, authorName, content, createdAt));
        return post;
    }
}
