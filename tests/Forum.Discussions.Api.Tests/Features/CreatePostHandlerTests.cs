using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Features.CreatePost;
using FunctionalPrimitives.Errors;

namespace Forum.Discussions.Api.Tests.Features;

public class CreatePostHandlerTests
{
    private static readonly UserId Alice = UserId.From(Guid.CreateVersion7());
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private readonly FakePostRepository _posts = new();
    private readonly FakeBlockedAuthors _blockedAuthors = new();
    private readonly CreatePostHandler _handler;

    public CreatePostHandlerTests() =>
        _handler = new CreatePostHandler(_posts, _blockedAuthors, new FixedTimeProvider(Now));

    [Fact]
    public async Task Handle_ValidPost_SavesItAndReturnsItsId()
    {
        var result = await _handler.HandleAsync(
            new CreatePostCommand(Alice, "alice@forum.test", "Hello, forum!"),
            CancellationToken.None
        );

        var post = _posts.Added.ShouldHaveSingleItem();
        result.Value.ShouldBe(post.Id);
        post.AuthorId.ShouldBe(Alice);
        post.AuthorName.Value.ShouldBe("alice@forum.test");
        post.Content.Value.ShouldBe("Hello, forum!");
        post.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public async Task Handle_BlockedAuthor_FailsWithForbidden_AndSavesNothing()
    {
        _blockedAuthors.Blocked.Add(Alice);

        var result = await _handler.HandleAsync(
            new CreatePostCommand(Alice, "alice@forum.test", "Hello, forum!"),
            CancellationToken.None
        );

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ForbiddenError>();
        _posts.Added.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_InvalidContent_FailsWithValidation_AndSavesNothing()
    {
        var result = await _handler.HandleAsync(
            new CreatePostCommand(Alice, "alice@forum.test", "  "),
            CancellationToken.None
        );

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
        _posts.Added.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_InvalidContentAndName_ReportsBothErrors()
    {
        var result = await _handler.HandleAsync(new CreatePostCommand(Alice, "", ""), CancellationToken.None);

        result.Errors.Count.ShouldBe(2);
        result.Errors.ShouldAllBe(e => e is ValidationError);
    }
}
