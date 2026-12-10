using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Forum.Contracts.Moderation;
using Forum.Moderation.Api.IntegrationTests.Fixtures;

namespace Forum.Moderation.Api.IntegrationTests;

// With AI assessment on: a report waits as pending, Moderation publishes ReportSubmitted and assesses the report
// when ReportSubmitted comes back. KeywordAssessor stands in for the language model.
[Collection(PostgresCollection.Name)]
public sealed class AssessedReportsApiTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private static readonly Uri Reports = new("/api/reports", UriKind.Relative);

    private readonly Guid _frank = Guid.NewGuid();
    private readonly KeywordAssessor _assessor = new();
    private ModerationWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new ModerationWebApplicationFactory(postgres.Container.GetConnectionString(), _assessor);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task SubmitReport_IsPending_AndPublishesReportSubmitted_ButCountsNothing()
    {
        var post = await _factory.PostByAsync(_frank, "You are all idiots.");

        for (var i = 0; i < 5; i++)
        {
            (await SubmitAsync(Guid.NewGuid(), post)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var view = (await GetReportedUserAsync(_frank))!;
        view.ValidReporterCount.ShouldBe(0);
        view.PendingCount.ShouldBe(5);
        view.Reports.ShouldAllBe(r => r.Status == "Pending" && r.Assessment == null);
        var messages = await _factory.OutboxMessagesAsync();
        messages.Count.ShouldBe(5);
        messages.ShouldAllBe(m => m.Type == nameof(ReportSubmitted));
        _assessor.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task ReportSubmitted_FiveViolations_ReachTheThresholdOnce()
    {
        var post = await _factory.PostByAsync(_frank, "You are all idiots.");
        for (var i = 0; i < 6; i++)
        {
            await SubmitAsync(Guid.NewGuid(), post);
        }

        await DeliverReportSubmittedAsync();

        var view = (await GetReportedUserAsync(_frank))!;
        view.ValidReporterCount.ShouldBe(6);
        view.PendingCount.ShouldBe(0);
        view.ThresholdReachedAt.ShouldNotBeNull();
        var assessment = view.Reports[0].Assessment.ShouldNotBeNull();
        assessment.Violates.ShouldBeTrue();
        assessment.RuleId.ShouldBe("R1");
        assessment.Rationale.ShouldBe("Insults other members.");
        assessment.RulesVersion.ShouldBe("v1");
        (await _factory.OutboxMessagesAsync())
            .Where(m => m.Type == nameof(UserReportThresholdReached))
            .ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ReportSubmitted_HarmlessPost_IsRejected_AndTheReporterCannotReportAgain()
    {
        var alice = Guid.NewGuid();
        await SubmitAsync(alice, await _factory.PostByAsync(_frank, "Nice weather today."));

        await DeliverReportSubmittedAsync();

        var view = (await GetReportedUserAsync(_frank))!;
        view.ValidReporterCount.ShouldBe(0);
        var report = view.Reports.ShouldHaveSingleItem();
        report.Status.ShouldBe("Rejected");
        report.Assessment!.Violates.ShouldBeFalse();
        report.Assessment.RuleId.ShouldBeNull();

        var again = await SubmitAsync(alice, await _factory.PostByAsync(_frank, "You are all idiots."));
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ReportSubmitted_FourViolationsAndOneHarmlessPost_DoNotReachTheThreshold()
    {
        var abusive = await _factory.PostByAsync(_frank, "You are all idiots.");
        var harmless = await _factory.PostByAsync(_frank, "Nice weather today.");
        for (var i = 0; i < 4; i++)
        {
            await SubmitAsync(Guid.NewGuid(), abusive);
        }

        await SubmitAsync(Guid.NewGuid(), harmless);

        await DeliverReportSubmittedAsync();

        var view = (await GetReportedUserAsync(_frank))!;
        view.ValidReporterCount.ShouldBe(4);
        view.Reports.Count(r => r.Status == "Rejected").ShouldBe(1);
        view.ThresholdReachedAt.ShouldBeNull();
        (await _factory.OutboxMessagesAsync()).ShouldNotContain(m => m.Type == nameof(UserReportThresholdReached));
    }

    [Fact]
    public async Task ReportSubmitted_DeliveredAgain_DoesNotAssessAgain()
    {
        await SubmitAsync(Guid.NewGuid(), await _factory.PostByAsync(_frank, "You are all idiots."));
        var submitted = (await ReportSubmittedEventsAsync()).ShouldHaveSingleItem();

        await _factory.DeliverAsync(submitted);
        await _factory.DeliverAsync(submitted with { EventId = Guid.CreateVersion7() });

        _assessor.Calls.ShouldBe(1);
        (await GetReportedUserAsync(_frank))!.ValidReporterCount.ShouldBe(1);
    }

    [Fact]
    public async Task GetMyStanding_AssessedReport_ShowsTheVerdictButNotItsRationale()
    {
        // The rationale is written from a prompt that holds the reporter's reason, so it could repeat it.
        await SubmitAsync(Guid.NewGuid(), await _factory.PostByAsync(_frank, "You are all idiots."));
        await DeliverReportSubmittedAsync();

        var json = await _factory.CreateClientFor(_frank).GetStringAsync(new Uri("/api/reports/me", UriKind.Relative));

        using var document = JsonDocument.Parse(json);
        var verdict = document
            .RootElement.GetProperty("reports")
            .EnumerateArray()
            .ShouldHaveSingleItem()
            .GetProperty("assessment");
        verdict.GetProperty("violates").GetBoolean().ShouldBeTrue();
        verdict.GetProperty("ruleId").GetString().ShouldBe("R1");
        verdict.TryGetProperty("rationale", out _).ShouldBeFalse();
        json.ShouldNotContain("Insults other members.");
    }

    // What the broker would do: hand every ReportSubmitted in the outbox back to Moderation's consumer.
    private async Task DeliverReportSubmittedAsync()
    {
        foreach (var submitted in await ReportSubmittedEventsAsync())
        {
            await _factory.DeliverAsync(submitted);
        }
    }

    private async Task<List<ReportSubmitted>> ReportSubmittedEventsAsync() =>
        [
            .. (await _factory.OutboxMessagesAsync())
                .Where(m => m.Type == nameof(ReportSubmitted))
                .Select(m => JsonSerializer.Deserialize<ReportSubmitted>(m.Payload, JsonSerializerOptions.Web)!),
        ];

    private Task<HttpResponseMessage> SubmitAsync(Guid reporter, Guid postId) =>
        _factory
            .CreateClientFor(reporter)
            .PostAsJsonAsync(
                Reports,
                new
                {
                    postId,
                    category = "Harassment",
                    text = "Insults everyone.",
                }
            );

    private Task<ReportedUser?> GetReportedUserAsync(Guid userId) =>
        _factory
            .CreateClientFor(Guid.NewGuid())
            .GetFromJsonAsync<ReportedUser>(new Uri($"/api/reports/users/{userId}", UriKind.Relative));

    private sealed record ReportedUser(
        Guid UserId,
        int ValidReporterCount,
        int PendingCount,
        int BlockThreshold,
        DateTimeOffset? ThresholdReachedAt,
        List<Report> Reports
    );

    private sealed record Report(Guid Id, string Status, Assessment? Assessment);

    private sealed record Assessment(
        bool Violates,
        string? RuleId,
        string Rationale,
        string RulesVersion,
        DateTimeOffset AssessedAt
    );
}
