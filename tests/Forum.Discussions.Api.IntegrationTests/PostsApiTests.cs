using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Forum.Contracts.Discussions;
using Forum.Contracts.Identity;
using Forum.Discussions.Api.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;

namespace Forum.Discussions.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class PostsApiTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private static readonly Uri Posts = new("/api/posts", UriKind.Relative);
    private static readonly Uri MyPostCount = new("/api/posts/mine/count", UriKind.Relative);

    private DiscussionsWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new DiscussionsWebApplicationFactory(postgres.Container.GetConnectionString());
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Endpoints_WithoutToken_Return401()
    {
        var client = _factory.CreateClient();

        (await client.GetAsync(Posts)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync(Posts, new { content = "Hi" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Endpoints_WithTokenForAnotherAudience_Return401()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new(
            "Bearer",
            TestTokens.For(Guid.NewGuid(), "alice@forum.test", audience: "another-api")
        );

        (await client.GetAsync(Posts)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreatePost_Valid_Returns201_AndThePostIsListed()
    {
        var alice = Guid.NewGuid();
        var client = _factory.CreateClientFor(alice, "alice@forum.test");

        var response = await client.PostAsJsonAsync(Posts, new { content = "Hello, forum!" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var created = (await response.Content.ReadFromJsonAsync<CreatedPost>())!;

        var page = (await client.GetFromJsonAsync<PostsPage>(Posts))!;
        var post = page.Items.ShouldHaveSingleItem();
        post.Id.ShouldBe(created.Id);
        post.AuthorId.ShouldBe(alice);
        post.AuthorName.ShouldBe("alice@forum.test");
        post.Content.ShouldBe("Hello, forum!");
        page.NextCursor.ShouldBeNull();
    }

    [Fact]
    public async Task CreatePost_Valid_SavesPostCreatedToTheOutbox()
    {
        var alice = Guid.NewGuid();
        var client = _factory.CreateClientFor(alice, "alice@forum.test");

        var response = await client.PostAsJsonAsync(Posts, new { content = "Hello, forum!" });
        var created = (await response.Content.ReadFromJsonAsync<CreatedPost>())!;

        var message = (await _factory.OutboxMessagesAsync()).ShouldHaveSingleItem();
        message.Type.ShouldBe(nameof(PostCreated));
        message.ProcessedAt.ShouldBeNull();
        var payload = JsonSerializer.Deserialize<PostCreated>(message.Payload, JsonSerializerOptions.Web)!;
        payload.EventId.ShouldBe(message.Id);
        payload.PostId.ShouldBe(created.Id);
        payload.AuthorId.ShouldBe(alice);
        payload.AuthorName.ShouldBe("alice@forum.test");
        payload.Content.ShouldBe("Hello, forum!");
        payload.OccurredAt.ShouldBe(message.OccurredAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreatePost_BlankContent_Returns400_AndSavesNothing(string content)
    {
        var client = _factory.CreateClientFor(Guid.NewGuid());

        var response = await client.PostAsJsonAsync(Posts, new { content });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        problem.Detail.ShouldNotBeNull().ShouldContain("Post content");
        (await client.GetFromJsonAsync<PostsPage>(Posts))!.Items.ShouldBeEmpty();
        (await _factory.OutboxMessagesAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task CreatePost_TooLong_Returns400()
    {
        var client = _factory.CreateClientFor(Guid.NewGuid());

        var response = await client.PostAsJsonAsync(Posts, new { content = new string('x', 5001) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreatePost_ContentWithNulCharacter_Returns400_AndSavesNothing()
    {
        var client = _factory.CreateClientFor(Guid.NewGuid());

        var response = await client.PostAsJsonAsync(Posts, new { content = "hi\0there" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.GetFromJsonAsync<PostsPage>(Posts))!.Items.ShouldBeEmpty();
        (await _factory.OutboxMessagesAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task CreatePost_AfterUserBlocked_Returns403_ButOthersCanStillPost()
    {
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        var aliceClient = _factory.CreateClientFor(alice);
        (await aliceClient.PostAsJsonAsync(Posts, new { content = "Before the block" })).EnsureSuccessStatusCode();

        await _factory.DeliverAsync(new UserBlocked(Guid.NewGuid(), DateTimeOffset.UtcNow, alice));

        var blocked = await aliceClient.PostAsJsonAsync(Posts, new { content = "After the block" });
        blocked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var bobsPost = await _factory
            .CreateClientFor(bob, "bob@forum.test")
            .PostAsJsonAsync(Posts, new { content = "Bob is fine" });
        bobsPost.StatusCode.ShouldBe(HttpStatusCode.Created);

        // The blocked author's earlier post stays visible.
        var page = (await aliceClient.GetFromJsonAsync<PostsPage>(Posts))!;
        page.Items.Select(p => p.Content).ShouldBe(["Bob is fine", "Before the block"]);
    }

    [Fact]
    public async Task CountMyPosts_CountsOnlyTheCallersPosts()
    {
        var alice = _factory.CreateClientFor(Guid.NewGuid(), "alice@forum.test");
        var bob = _factory.CreateClientFor(Guid.NewGuid(), "bob@forum.test");
        foreach (var n in Enumerable.Range(1, 3))
        {
            (await alice.PostAsJsonAsync(Posts, new { content = $"Alice {n}" })).EnsureSuccessStatusCode();
        }
        (await bob.PostAsJsonAsync(Posts, new { content = "Bob" })).EnsureSuccessStatusCode();

        (await alice.GetFromJsonAsync<PostCount>(MyPostCount))!.Count.ShouldBe(3);
        (await bob.GetFromJsonAsync<PostCount>(MyPostCount))!.Count.ShouldBe(1);
        (await _factory.CreateClientFor(Guid.NewGuid()).GetFromJsonAsync<PostCount>(MyPostCount))!.Count.ShouldBe(0);
    }

    [Fact]
    public async Task CountMyPosts_WithoutToken_Returns401()
    {
        (await _factory.CreateClient().GetAsync(MyPostCount)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UserBlocked_DeliveredTwice_IsHarmless()
    {
        var alice = Guid.NewGuid();
        var blocked = new UserBlocked(Guid.NewGuid(), DateTimeOffset.UtcNow, alice);

        await _factory.DeliverAsync(blocked);
        await _factory.DeliverAsync(blocked);

        var response = await _factory.CreateClientFor(alice).PostAsJsonAsync(Posts, new { content = "Hi" });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ListPosts_PagesNewestFirst_UntilThereIsNoNextCursor()
    {
        var client = _factory.CreateClientFor(Guid.NewGuid());
        foreach (var n in Enumerable.Range(1, 5))
        {
            (await client.PostAsJsonAsync(Posts, new { content = $"Post {n}" })).EnsureSuccessStatusCode();
        }

        var first = (await client.GetFromJsonAsync<PostsPage>(new Uri("/api/posts?limit=2", UriKind.Relative)))!;
        var second = (
            await client.GetFromJsonAsync<PostsPage>(
                new Uri($"/api/posts?limit=2&before={first.NextCursor}", UriKind.Relative)
            )
        )!;
        var third = (
            await client.GetFromJsonAsync<PostsPage>(
                new Uri($"/api/posts?limit=2&before={second.NextCursor}", UriKind.Relative)
            )
        )!;

        first.Items.Select(p => p.Content).ShouldBe(["Post 5", "Post 4"]);
        second.Items.Select(p => p.Content).ShouldBe(["Post 3", "Post 2"]);
        third.Items.Select(p => p.Content).ShouldBe(["Post 1"]);
        third.NextCursor.ShouldBeNull();
    }

    [Fact]
    public async Task ListPosts_ExactlyOneFullPage_HasNoNextCursor()
    {
        var client = _factory.CreateClientFor(Guid.NewGuid());
        foreach (var n in Enumerable.Range(1, 2))
        {
            (await client.PostAsJsonAsync(Posts, new { content = $"Post {n}" })).EnsureSuccessStatusCode();
        }

        var page = (await client.GetFromJsonAsync<PostsPage>(new Uri("/api/posts?limit=2", UriKind.Relative)))!;

        page.Items.Count.ShouldBe(2);
        page.NextCursor.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task ListPosts_LimitOutOfRange_Returns400(int limit)
    {
        var client = _factory.CreateClientFor(Guid.NewGuid());

        var response = await client.GetAsync(new Uri($"/api/posts?limit={limit}", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private sealed record CreatedPost(Guid Id);

    private sealed record PostCount(int Count);

    private sealed record PostsPage(List<PostItem> Items, Guid? NextCursor);

    private sealed record PostItem(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTimeOffset CreatedAt);
}
