using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Forum.Contracts.Identity;
using Forum.Moderation.Api.IntegrationTests.Fixtures;

namespace Forum.Moderation.Api.IntegrationTests;

// The account page's reads: the caller's standing with the reports about them, and the reports they submitted.
// Each reads only the caller's own data, taken from the token.
[Collection(PostgresCollection.Name)]
public sealed class MyReportsApiTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private static readonly Uri Reports = new("/api/reports", UriKind.Relative);
    private static readonly Uri Me = new("/api/reports/me", UriKind.Relative);
    private static readonly Uri Submitted = new("/api/reports/submitted", UriKind.Relative);

    private readonly Guid _frank = Guid.NewGuid();
    private readonly Guid _alice = Guid.NewGuid();
    private ModerationWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new ModerationWebApplicationFactory(postgres.Container.GetConnectionString());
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

        (await client.GetAsync(Me)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync(Submitted)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMyStanding_NeverReported_ReturnsAnEmptyStanding()
    {
        var standing = (await _factory.CreateClientFor(_frank).GetFromJsonAsync<Standing>(Me))!;

        standing.Blocked.ShouldBeFalse();
        standing.BlockedAt.ShouldBeNull();
        standing.ValidReporterCount.ShouldBe(0);
        standing.PendingCount.ShouldBe(0);
        standing.BlockThreshold.ShouldBe(5);
        standing.ThresholdReachedAt.ShouldBeNull();
        standing.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetMyStanding_Reported_ShowsTheReportsNewestFirst_WithTheCitedPost()
    {
        var older = await _factory.PostByAsync(_frank, "Buy cheap pills");
        var newer = await _factory.PostByAsync(_frank, "More pills");
        await SubmitAsync(_alice, older, "Spam");
        await SubmitAsync(Guid.NewGuid(), newer, "Harassment");

        var standing = (await _factory.CreateClientFor(_frank).GetFromJsonAsync<Standing>(Me))!;

        standing.ValidReporterCount.ShouldBe(2);
        standing.Reports.Select(r => r.Category).ShouldBe(["Harassment", "Spam"]);
        standing.Reports.Select(r => r.Post.Id).ShouldBe([newer, older]);
        standing.Reports.Select(r => r.Post.Excerpt).ShouldBe(["More pills", "Buy cheap pills"]);
        standing.Reports.ShouldAllBe(r => r.Status == "Valid" && r.Assessment == null);
    }

    [Fact]
    public async Task GetMyStanding_NeverShowsTheReporterOrTheirReason()
    {
        await SubmitAsync(_alice, await _factory.PostByAsync(_frank), "Spam");

        var json = await _factory.CreateClientFor(_frank).GetStringAsync(Me);

        using var document = JsonDocument.Parse(json);
        var report = document.RootElement.GetProperty("reports").EnumerateArray().ShouldHaveSingleItem();
        report.TryGetProperty("text", out _).ShouldBeFalse();
        report.TryGetProperty("reporterId", out _).ShouldBeFalse();
        json.ShouldNotContain(_alice.ToString());
        json.ShouldNotContain(ReasonText);
    }

    [Fact]
    public async Task GetMyStanding_ShowsOnlyReportsAboutTheCaller()
    {
        await SubmitAsync(_alice, await _factory.PostByAsync(_frank), "Spam");

        var standing = (await _factory.CreateClientFor(_alice).GetFromJsonAsync<Standing>(Me))!;

        standing.ValidReporterCount.ShouldBe(0);
        standing.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetMyStanding_AfterTheThresholdAndTheBlock_IsBlocked()
    {
        var post = await _factory.PostByAsync(_frank);
        for (var i = 0; i < 5; i++)
        {
            await SubmitAsync(Guid.NewGuid(), post, "Spam");
        }

        var blockedAt = DateTimeOffset.UtcNow;
        await _factory.DeliverAsync(new UserBlocked(Guid.CreateVersion7(), blockedAt, _frank));

        var standing = (await _factory.CreateClientFor(_frank).GetFromJsonAsync<Standing>(Me))!;
        standing.Blocked.ShouldBeTrue();
        standing.BlockedAt.ShouldNotBeNull().ShouldBe(blockedAt, TimeSpan.FromMilliseconds(1));
        standing.ValidReporterCount.ShouldBe(5);
        standing.ThresholdReachedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task ListMySubmittedReports_NoneSubmitted_ReturnsNoItems()
    {
        var page = (await _factory.CreateClientFor(_alice).GetFromJsonAsync<SubmittedPage>(Submitted))!;

        page.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task ListMySubmittedReports_ShowsTheCallersReportsNewestFirst_WithWhomTheyReported()
    {
        var bob = Guid.NewGuid();
        var franksPost = await _factory.PostByAsync(_frank, "Buy cheap pills", "frank@forum.test");
        var bobsPost = await _factory.PostByAsync(bob, "Old post");
        await SubmitAsync(_alice, franksPost, "Spam");
        await SubmitAsync(_alice, bobsPost, "Other");
        await SubmitAsync(Guid.NewGuid(), franksPost, "Harassment");

        var page = (await _factory.CreateClientFor(_alice).GetFromJsonAsync<SubmittedPage>(Submitted))!;

        page.Items.Count.ShouldBe(2);
        var (latest, first) = (page.Items[0], page.Items[1]);
        latest.ReportedUser.ShouldBe(new ReportedUserRef(bob, null));
        latest.Category.ShouldBe("Other");
        first.ReportedUser.ShouldBe(new ReportedUserRef(_frank, "frank@forum.test"));
        first.Category.ShouldBe("Spam");
        first.Text.ShouldBe(ReasonText);
        first.Status.ShouldBe("Valid");
        first.Post.ShouldBe(new PostView(franksPost, "Buy cheap pills"));
        first.Assessment.ShouldBeNull();
    }

    private const string ReasonText = "Selling pills in every thread.";

    private async Task SubmitAsync(Guid reporter, Guid postId, string category)
    {
        var response = await _factory
            .CreateClientFor(reporter)
            .PostAsJsonAsync(
                Reports,
                new
                {
                    postId,
                    category,
                    text = ReasonText,
                }
            );
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    private sealed record Standing(
        bool Blocked,
        DateTimeOffset? BlockedAt,
        int ValidReporterCount,
        int PendingCount,
        int BlockThreshold,
        DateTimeOffset? ThresholdReachedAt,
        List<ReportAboutMe> Reports
    );

    private sealed record ReportAboutMe(
        Guid Id,
        string Category,
        string Status,
        DateTimeOffset SubmittedAt,
        PostView Post,
        JsonElement? Assessment
    );

    private sealed record SubmittedPage(List<SubmittedReport> Items);

    private sealed record SubmittedReport(
        Guid Id,
        ReportedUserRef ReportedUser,
        string Category,
        string Text,
        string Status,
        DateTimeOffset SubmittedAt,
        PostView Post,
        JsonElement? Assessment
    );

    private sealed record ReportedUserRef(Guid Id, string? Name);

    private sealed record PostView(Guid Id, string? Excerpt);
}
