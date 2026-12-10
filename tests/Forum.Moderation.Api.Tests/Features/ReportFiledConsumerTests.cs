using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Features.AssessReport;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using DomainReportFiled = Forum.Moderation.Api.Domain.Reports.ReportFiled;
using ReportFiled = Forum.Contracts.Moderation.ReportFiled;

namespace Forum.Moderation.Api.Tests.Features;

public sealed class ReportFiledConsumerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly ReportingPolicy Assessed = ReportingPolicy.Create(5, assessReports: true).Value;
    private static readonly Reason Insult = Reason.Create("Harassment", "Calls people idiots.").Value;

    private readonly FakeReportedUsers _reportedUsers = new();
    private readonly FakePostSnapshots _postSnapshots = new();
    private readonly FakeReportAssessor _assessor = new();
    private readonly UserId _frank = UserId.From(Guid.NewGuid());
    private readonly PostSnapshot _franksPost;

    public ReportFiledConsumerTests()
    {
        _franksPost = new PostSnapshot(PostId.From(Guid.NewGuid()), _frank, "You are all idiots.", Now.AddDays(-1));
        _postSnapshots.Snapshots[_franksPost.PostId] = _franksPost;
    }

    [Fact]
    public async Task Handle_Violation_SavesTheReportAsValid()
    {
        var filed = FilePendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));

        var result = await HandleAsync(filed);

        result.IsSuccess.ShouldBeTrue();
        _assessor.Assessed.ShouldHaveSingleItem().ShouldBe(_franksPost);
        var report = _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem();
        report.Status.ShouldBe(ReportStatus.Valid);
        report.Assessment!.RuleId.ShouldBe("R1");
    }

    [Fact]
    public async Task Handle_NoViolation_SavesTheReportAsRejected()
    {
        var filed = FilePendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: false, null));

        (await HandleAsync(filed)).IsSuccess.ShouldBeTrue();

        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Rejected);
    }

    [Fact]
    public async Task Handle_AlreadyAssessed_DoesNotAskTheAssessorAgain()
    {
        var filed = FilePendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));
        await HandleAsync(filed);
        var saves = _reportedUsers.SaveAttempts;

        var again = await HandleAsync(filed with { EventId = Guid.NewGuid() });

        again.IsSuccess.ShouldBeTrue();
        _assessor.Assessed.Count.ShouldBe(1);
        _reportedUsers.SaveAttempts.ShouldBe(saves);
    }

    [Fact]
    public async Task Handle_UnusableVerdict_FailsAndLeavesTheReportPending()
    {
        var filed = FilePendingReport();
        _assessor.Verdicts.Enqueue(Result.Failure<Assessment>(new UnexpectedError("Not JSON.")));
        var saves = _reportedUsers.SaveAttempts;

        var result = await HandleAsync(filed);

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<UnexpectedError>();
        _reportedUsers.SaveAttempts.ShouldBe(saves);
        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Pending);
    }

    [Fact]
    public async Task Handle_AssessorUnreachable_Throws_SoTheMessageIsRetried()
    {
        var filed = FilePendingReport();
        _assessor.Unreachable = new HttpRequestException("Connection refused.");

        await Should.ThrowAsync<HttpRequestException>(() => HandleAsync(filed));

        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Pending);
    }

    [Fact]
    public async Task Handle_UnknownReport_FailsWithNotFound()
    {
        var unknown = new ReportFiled(Guid.NewGuid(), Now, Guid.NewGuid(), _frank.Value, _franksPost.PostId.Value);

        var result = await HandleAsync(unknown);

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<NotFoundError>();
        _assessor.Assessed.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_ConcurrentSave_ReloadsAndRecordsTheVerdict()
    {
        var filed = FilePendingReport();
        _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));
        _reportedUsers.ConflictsToSimulate = 1;

        (await HandleAsync(filed)).IsSuccess.ShouldBeTrue();

        _assessor.Assessed.Count.ShouldBe(1);
        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Status.ShouldBe(ReportStatus.Valid);
    }

    [Fact]
    public async Task Handle_FifthViolation_ReachesTheThreshold()
    {
        var filed = Enumerable.Range(0, 5).Select(_ => FilePendingReport()).ToList();

        foreach (var report in filed)
        {
            _assessor.Verdicts.Enqueue(Verdict(violates: true, "R1"));
            (await HandleAsync(report)).IsSuccess.ShouldBeTrue();
        }

        var frank = _reportedUsers.Saved[_frank];
        frank.ValidReporterCount.ShouldBe(5);
        frank.DomainEvents.OfType<ThresholdReached>().ShouldHaveSingleItem();
    }

    // Files a pending report by a new reporter about frank, as FileReport would have saved it, and returns the
    // integration event it publishes.
    private ReportFiled FilePendingReport()
    {
        var frank = _reportedUsers.Saved.GetValueOrDefault(_frank) ?? ReportedUser.Start(_frank);
        var reportId = frank.FileReport(UserId.From(Guid.NewGuid()), _franksPost, Insult, Assessed, Now).Value;
        _reportedUsers.Store(frank);
        frank.DomainEvents.OfType<DomainReportFiled>().Last().Status.ShouldBe(ReportStatus.Pending);
        return new ReportFiled(Guid.NewGuid(), Now, reportId.Value, _frank.Value, _franksPost.PostId.Value);
    }

    private static Result<Assessment> Verdict(bool violates, string? ruleId) =>
        Assessment.Create(violates, ruleId, violates ? "A personal attack." : "Harmless.", Now.AddMinutes(1));

    private Task<Result<FunctionalPrimitives.Unit>> HandleAsync(ReportFiled filed) =>
        new ReportFiledConsumer(_reportedUsers, _postSnapshots, _assessor, Assessed).HandleAsync(
            filed,
            CancellationToken.None
        );
}
