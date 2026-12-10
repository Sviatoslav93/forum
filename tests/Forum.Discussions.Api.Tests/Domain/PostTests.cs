using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;

namespace Forum.Discussions.Api.Tests.Domain;

public class PostTests
{
    private static readonly UserId Alice = UserId.From(Guid.CreateVersion7());
    private static readonly AuthorName AliceName = AuthorName.Create("alice@forum.test").Value;
    private static readonly PostContent Content = PostContent.Create("Hello, forum!").Value;
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsAuthorContentAndTime()
    {
        var post = Post.Create(Alice, AliceName, Content, Now);

        post.Id.Value.ShouldNotBe(Guid.Empty);
        post.AuthorId.ShouldBe(Alice);
        post.AuthorName.ShouldBe(AliceName);
        post.Content.ShouldBe(Content);
        post.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_RaisesPostCreated()
    {
        var post = Post.Create(Alice, AliceName, Content, Now);

        post.DomainEvents.ShouldHaveSingleItem().ShouldBe(new PostCreated(post.Id, Alice, AliceName, Content, Now));
    }

    [Fact]
    public void Create_TruncatesTimeToWholeMicroseconds()
    {
        // The database keeps microseconds; the post and its event must carry the time that is stored.
        var post = Post.Create(Alice, AliceName, Content, Now.AddTicks(7));

        post.CreatedAt.ShouldBe(Now);
        post.DomainEvents.ShouldHaveSingleItem().ShouldBe(new PostCreated(post.Id, Alice, AliceName, Content, Now));
    }

    [Fact]
    public void Create_GivesEachPostItsOwnId()
    {
        var first = Post.Create(Alice, AliceName, Content, Now);
        var second = Post.Create(Alice, AliceName, Content, Now);

        first.Id.ShouldNotBe(second.Id);
    }

    [Fact]
    public void Create_LaterPost_HasGreaterId()
    {
        // The list query pages by ID; it relies on IDs growing with time (Guid v7).
        var first = Post.Create(Alice, AliceName, Content, Now);
        Thread.Sleep(2);
        var second = Post.Create(Alice, AliceName, Content, Now);

        string.CompareOrdinal(second.Id.Value.ToString(), first.Id.Value.ToString()).ShouldBePositive();
    }
}
