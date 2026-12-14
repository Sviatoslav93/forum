using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Features.AssessReport;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using DomainReportSubmitted = Forum.Moderation.Api.Domain.Reports.ReportSubmitted;
using ReportSubmitted = Forum.Contracts.Moderation.ReportSubmitted;

namespace Forum.Moderation.Api.Tests.Features;

public sealed class ReportSubmittedConsumerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly ReportingPolicy Assessed = ReportingPolicy.Create(5, assessReports: true).Value;
    private static readonly Reason Insult = Reason.Create("Harassment", "Calls people idiots.").Value;

    private readonly FakeReportedUsers _reportedUsers = new();
    private readonly FakePostSnapshots _postSnapshots = new();
    private readonly FakeReportAssessor _assessor = new();
    private readonly UserId _frank = UserId.From(Guid.NewGuid());
    private readonly PostSnapshot _franksPost;

    public ReportSubmittedConsumerTests()
    {
        _franksPost = new PostSnapshot(PostId.From(Guid.NewGuid()), _frank, "You are all idiots.", Now.AddDays(-1));
        _postSnapshots.Snapshots[_franksPost.PostId] = _franksPost;
    }

    [Fact]
    public async Task Handle_Violation_SavesTheReportAsValid()
    {
        var submitted = SubmitPendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));

        var result = await HandleAsync(submitted);

        result.IsSuccess.ShouldBeTrue();
        _assessor.Assessed.ShouldHaveSingleItem().ShouldBe(_franksPost);
        var report = _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem();
        report.Status.ShouldBe(ReportStatus.Valid);
        report.Assessment!.RuleId.ShouldBe("R1");
    }

    [Fact]
    public async Task Handle_NoViolation_SavesTheReportAsRejected()
    {
        var submitted = SubmitPendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: false, null));

        (await HandleAsync(submitted)).IsSuccess.ShouldBeTrue();

        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Rejected);
    }

    [Fact]
    public async Task Handle_AlreadyAssessed_DoesNotAskTheAssessorAgain()
    {
        var submitted = SubmitPendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));
        await HandleAsync(submitted);
        var saves = _reportedUsers.SaveAttempts;

        var again = await HandleAsync(submitted with { EventId = Guid.NewGuid() });

        again.IsSuccess.ShouldBeTrue();
        _assessor.Assessed.Count.ShouldBe(1);
        _reportedUsers.SaveAttempts.ShouldBe(saves);
    }

    [Fact]
    public async Task Handle_UnusableVerdict_FailsAndLeavesTheReportPending()
    {
        var submitted = SubmitPendingReport();
        _assessor.Verdicts.Enqueue(Result.Failure<Assessment>(new TransientError("Not JSON.")));
        var saves = _reportedUsers.SaveAttempts;

        var result = await HandleAsync(submitted);

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<TransientError>();
        _reportedUsers.SaveAttempts.ShouldBe(saves);
        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Pending);
    }

    [Fact]
    public async Task Handle_AssessorUnreachable_Throws_SoTheMessageIsRetried()
    {
        var submitted = SubmitPendingReport();
        _assessor.Unreachable = new HttpRequestException("Connection refused.");

        await Should.ThrowAsync<HttpRequestException>(() => HandleAsync(submitted));

        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Pending);
    }

    [Fact]
    public async Task Handle_UnknownReport_FailsWithNotFound()
    {
        var unknown = new ReportSubmitted(Guid.NewGuid(), Now, Guid.NewGuid(), _frank.Value, _franksPost.PostId.Value);

        var result = await HandleAsync(unknown);

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<NotFoundError>();
        _assessor.Assessed.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_ConcurrentSave_ReloadsAndRecordsTheVerdict()
    {
        var submitted = SubmitPendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));
        _reportedUsers.ConflictsToSimulate = 1;

        (await HandleAsync(submitted)).IsSuccess.ShouldBeTrue();

        _assessor.Assessed.Count.ShouldBe(1);
        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Valid);
    }

    [Fact]
    public async Task Handle_FifthViolation_ReachesTheThreshold()
    {
        var submitted = Enumerable.Range(0, 5).Select(_ => SubmitPendingReport()).ToList();

        foreach (var report in submitted)
        {
            _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));
            (await HandleAsync(report)).IsSuccess.ShouldBeTrue();
        }

        var frank = _reportedUsers.Saved[_frank];
        frank.ValidReporterCount.ShouldBe(5);
        frank.DomainEvents.OfType<ThresholdReached>().ShouldHaveSingleItem();
    }

    // Submits a pending report by a new reporter about frank, as SubmitReport would have saved it, and returns the
    // integration event it publishes.
    private ReportSubmitted SubmitPendingReport()
    {
        var frank = _reportedUsers.Saved.GetValueOrDefault(_frank) ?? ReportedUser.Start(_frank);
        var reportId = frank.SubmitReport(UserId.From(Guid.NewGuid()), _franksPost, Insult, Assessed, Now).Value;
        _reportedUsers.Seed(frank);
        frank.DomainEvents.OfType<DomainReportSubmitted>().Last().Status.ShouldBe(ReportStatus.Pending);
        return new ReportSubmitted(Guid.NewGuid(), Now, reportId.Value, _frank.Value, _franksPost.PostId.Value);
    }

    private static Result<Assessment> Verdict(bool violates, string? ruleId) =>
        Assessment.Create(violates, ruleId, violates ? "A personal attack." : "Harmless.", Now.AddMinutes(1));

    private Task<Result<FunctionalPrimitives.Unit>> HandleAsync(ReportSubmitted submitted) =>
        new ReportSubmittedConsumer(_reportedUsers, _postSnapshots, _assessor, Assessed).HandleAsync(
            submitted,
            CancellationToken.None
        );
}
