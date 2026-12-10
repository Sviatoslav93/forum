using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Forum.Contracts.Identity;
using Forum.Contracts.Moderation;
using Forum.Moderation.Api.IntegrationTests.Fixtures;

namespace Forum.Moderation.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class ReportsApiTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private static readonly Uri Reports = new("/api/reports", UriKind.Relative);

    private readonly Guid _frank = Guid.NewGuid();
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

        (
            await client.PostAsJsonAsync(
                Reports,
                new
                {
                    postId = Guid.NewGuid(),
                    category = "Spam",
                    text = "x",
                }
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync(UserReports(_frank))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SubmitReport_Valid_Returns201_AndTheReportIsCounted()
    {
        var post = await _factory.PostByAsync(_frank);

        var response = await SubmitAsync(Guid.NewGuid(), post);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var created = (await response.Content.ReadFromJsonAsync<Created>())!;
        var view = (await GetReportedUserAsync(_frank))!;
        view.ValidReporterCount.ShouldBe(1);
        view.BlockThreshold.ShouldBe(5);
        view.ThresholdReachedAt.ShouldBeNull();
        var report = view.Reports.ShouldHaveSingleItem();
        report.Id.ShouldBe(created.Id);
        report.PostId.ShouldBe(post);
        report.Category.ShouldBe("Spam");
        report.Status.ShouldBe("Valid");
    }

    [Fact]
    public async Task SubmitReport_SameReporterAnotherPost_Returns409_AndTheCountStaysOne()
    {
        var alice = Guid.NewGuid();
        await SubmitAsync(alice, await _factory.PostByAsync(_frank));

        var duplicate = await SubmitAsync(alice, await _factory.PostByAsync(_frank, "More pills"));

        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await GetReportedUserAsync(_frank))!.ValidReporterCount.ShouldBe(1);
    }

    [Fact]
    public async Task SubmitReport_UnknownPost_Returns404()
    {
        var response = await SubmitAsync(Guid.NewGuid(), Guid.NewGuid());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SubmitReport_OwnPost_Returns400()
    {
        var response = await SubmitAsync(_frank, await _factory.PostByAsync(_frank));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SubmitReport_InvalidReason_Returns400_WithEveryError()
    {
        var client = _factory.CreateClientFor(Guid.NewGuid());

        var response = await client.PostAsJsonAsync(Reports, new { category = "Rude", text = "" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("errors").GetArrayLength().ShouldBe(3);
    }

    [Fact]
    public async Task SubmitReport_BlockedReporter_Returns403()
    {
        var alice = Guid.NewGuid();
        await _factory.DeliverAsync(new UserBlocked(Guid.CreateVersion7(), DateTimeOffset.UtcNow, alice));

        var response = await SubmitAsync(alice, await _factory.PostByAsync(_frank));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SubmitReport_FourDistinctReporters_PublishesNothing()
    {
        var post = await _factory.PostByAsync(_frank);

        for (var i = 0; i < 4; i++)
        {
            (await SubmitAsync(Guid.NewGuid(), post)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        (await _factory.OutboxMessagesAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task SubmitReport_FiveDistinctReporters_PublishesThresholdReachedOnce()
    {
        var post = await _factory.PostByAsync(_frank);

        for (var i = 0; i < 6; i++)
        {
            (await SubmitAsync(Guid.NewGuid(), post)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var message = (await _factory.OutboxMessagesAsync()).ShouldHaveSingleItem();
        message.Type.ShouldBe(nameof(UserReportThresholdReached));
        var published = JsonSerializer.Deserialize<UserReportThresholdReached>(
            message.Payload,
            JsonSerializerOptions.Web
        )!;
        published.UserId.ShouldBe(_frank);
        published.ValidReporterCount.ShouldBe(5);
        published.Threshold.ShouldBe(5);

        var view = (await GetReportedUserAsync(_frank))!;
        view.ValidReporterCount.ShouldBe(6);
        view.ThresholdReachedAt.ShouldBe(published.OccurredAt);
    }

    [Fact]
    public async Task SubmitReport_FiveDuplicatesFromOneReporter_CountOnce()
    {
        var alice = Guid.NewGuid();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            statuses.Add((await SubmitAsync(alice, await _factory.PostByAsync(_frank, $"Post {i}"))).StatusCode);
        }

        statuses.ShouldBe([HttpStatusCode.Created, .. Enumerable.Repeat(HttpStatusCode.Conflict, 4)]);
        (await GetReportedUserAsync(_frank))!.ValidReporterCount.ShouldBe(1);
        (await _factory.OutboxMessagesAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task SubmitReport_TenReportersAtOnce_AllCount_AndTheThresholdIsReachedOnce()
    {
        var post = await _factory.PostByAsync(_frank);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => SubmitAsync(Guid.NewGuid(), post)));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);
        (await GetReportedUserAsync(_frank))!.ValidReporterCount.ShouldBe(10);
        (await _factory.OutboxMessagesAsync()).ShouldHaveSingleItem().Type.ShouldBe(nameof(UserReportThresholdReached));
    }

    [Fact]
    public async Task SubmitReport_OneReporterTwiceAtOnce_OnlyOneCounts()
    {
        var alice = Guid.NewGuid();
        var posts = new[] { await _factory.PostByAsync(_frank), await _factory.PostByAsync(_frank, "More") };

        var responses = await Task.WhenAll(posts.Select(post => SubmitAsync(alice, post)));

        responses
            .Select(r => r.StatusCode)
            .ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict], ignoreOrder: true);
        (await GetReportedUserAsync(_frank))!.ValidReporterCount.ShouldBe(1);
    }

    [Fact]
    public async Task GetReportedUser_NeverReported_Returns404()
    {
        var response = await _factory.CreateClientFor(Guid.NewGuid()).GetAsync(UserReports(_frank));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PostCreated_DeliveredTwice_KeepsOneSnapshot()
    {
        var created = new Contracts.Discussions.PostCreated(
            Guid.CreateVersion7(),
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            _frank,
            "Pills",
            DateTimeOffset.UtcNow
        );

        await _factory.DeliverAsync(created);
        await _factory.DeliverAsync(created with { EventId = Guid.CreateVersion7(), Content = "Changed" });

        (await SubmitAsync(Guid.NewGuid(), created.PostId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private Task<HttpResponseMessage> SubmitAsync(Guid reporter, Guid postId) =>
        _factory
            .CreateClientFor(reporter)
            .PostAsJsonAsync(
                Reports,
                new
                {
                    postId,
                    category = "Spam",
                    text = "Selling pills in every thread.",
                }
            );

    private Task<ReportedUser?> GetReportedUserAsync(Guid userId) =>
        _factory.CreateClientFor(Guid.NewGuid()).GetFromJsonAsync<ReportedUser>(UserReports(userId));

    private static Uri UserReports(Guid userId) => new($"/api/reports/users/{userId}", UriKind.Relative);

    private sealed record Created(Guid Id);

    private sealed record ReportedUser(
        Guid UserId,
        int ValidReporterCount,
        int BlockThreshold,
        DateTimeOffset? ThresholdReachedAt,
        List<Report> Reports
    );

    private sealed record Report(
        Guid Id,
        Guid PostId,
        string Category,
        string Text,
        string Status,
        DateTimeOffset SubmittedAt
    );
}
