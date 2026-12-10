using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Errors;

namespace Forum.Moderation.Api.Tests.Domain;

// With AI assessment on, a report waits as Pending and counts only once an assessment finds it valid.
public sealed class ReportAssessmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly ReportingPolicy Assessed = ReportingPolicy.Create(5, assessReports: true).Value;
    private static readonly Reason Insult = Reason.Create("Harassment", "Calls people idiots.").Value;

    private static readonly Assessment Violates = Assessment
        .Create(violates: true, ruleId: "R1", rationale: "A personal attack.", Now.AddMinutes(1))
        .Value;

    private static readonly Assessment DoesNotViolate = Assessment
        .Create(violates: false, ruleId: null, rationale: "A polite disagreement.", Now.AddMinutes(1))
        .Value;

    private readonly UserId _frank = UserId.From(Guid.NewGuid());

    [Fact]
    public void SubmitReport_AssessedPolicy_ReportIsPending_AndDoesNotCount()
    {
        var frank = ReportedUser.Start(_frank);
        var alice = NewUser();
        var post = PostBy(_frank);

        var submitted = frank.SubmitReport(alice, post, Insult, Assessed, Now);

        var report = frank.Reports.ShouldHaveSingleItem();
        report.Status.ShouldBe(ReportStatus.Pending);
        report.Assessment.ShouldBeNull();
        frank.ValidReporterCount.ShouldBe(0);
        frank
            .DomainEvents.ShouldHaveSingleItem()
            .ShouldBe(new ReportSubmitted(submitted.Value, alice, _frank, post.PostId, ReportStatus.Pending));
    }

    [Fact]
    public void SubmitReport_FivePendingReports_DoNotReachTheThreshold()
    {
        var (frank, _) = ReportedBy(5);

        frank.ValidReporterCount.ShouldBe(0);
        frank.ThresholdReachedAt.ShouldBeNull();
        frank.DomainEvents.OfType<ThresholdReached>().ShouldBeEmpty();
    }

    [Fact]
    public void RecordAssessment_Violates_MakesTheReportValid_AndCountsIt()
    {
        var (frank, reports) = ReportedBy(1);
        frank.ClearDomainEvents();

        var recorded = frank.RecordAssessment(reports[0], Violates, Assessed);

        recorded.IsSuccess.ShouldBeTrue();
        var report = frank.Reports.ShouldHaveSingleItem();
        report.Status.ShouldBe(ReportStatus.Valid);
        report.Assessment.ShouldBe(Violates);
        frank.ValidReporterCount.ShouldBe(1);
        frank.DomainEvents.ShouldHaveSingleItem().ShouldBe(new ReportAssessed(reports[0], _frank, ReportStatus.Valid));
    }

    [Fact]
    public void RecordAssessment_DoesNotViolate_RejectsTheReport_WhichDoesNotCount()
    {
        var (frank, reports) = ReportedBy(1);

        frank.RecordAssessment(reports[0], DoesNotViolate, Assessed).IsSuccess.ShouldBeTrue();

        var report = frank.Reports.ShouldHaveSingleItem();
        report.Status.ShouldBe(ReportStatus.Rejected);
        report.Assessment.ShouldBe(DoesNotViolate);
        frank.ValidReporterCount.ShouldBe(0);
    }

    [Fact]
    public void SubmitReport_AfterARejectedReport_IsStillADuplicate()
    {
        var frank = ReportedUser.Start(_frank);
        var alice = NewUser();
        var first = frank.SubmitReport(alice, PostBy(_frank), Insult, Assessed, Now).Value;
        frank.RecordAssessment(first, DoesNotViolate, Assessed).IsSuccess.ShouldBeTrue();

        var second = frank.SubmitReport(alice, PostBy(_frank), Insult, Assessed, Now);

        second.Errors.ShouldHaveSingleItem().ShouldBeOfType<ConflictError>();
        frank.Reports.ShouldHaveSingleItem();
    }

    [Fact]
    public void RecordAssessment_FifthValidReport_ReachesTheThresholdOnce_AtTheAssessmentTime()
    {
        var (frank, reports) = ReportedBy(6);
        for (var i = 0; i < 4; i++)
        {
            frank.RecordAssessment(reports[i], Violates, Assessed).IsSuccess.ShouldBeTrue();
        }

        frank.DomainEvents.OfType<ThresholdReached>().ShouldBeEmpty();

        frank.RecordAssessment(reports[4], Violates, Assessed).IsSuccess.ShouldBeTrue();
        frank.RecordAssessment(reports[5], Violates, Assessed).IsSuccess.ShouldBeTrue();

        frank.ValidReporterCount.ShouldBe(6);
        frank.ThresholdReachedAt.ShouldBe(Violates.AssessedAt);
        frank
            .DomainEvents.OfType<ThresholdReached>()
            .ShouldHaveSingleItem()
            .ShouldBe(new ThresholdReached(_frank, ValidReporterCount: 5, Threshold: 5, Violates.AssessedAt));
    }

    [Fact]
    public void RecordAssessment_FourValidAndOneRejected_DoesNotReachTheThreshold()
    {
        var (frank, reports) = ReportedBy(5);
        for (var i = 0; i < 4; i++)
        {
            frank.RecordAssessment(reports[i], Violates, Assessed).IsSuccess.ShouldBeTrue();
        }

        frank.RecordAssessment(reports[4], DoesNotViolate, Assessed).IsSuccess.ShouldBeTrue();

        frank.ValidReporterCount.ShouldBe(4);
        frank.ThresholdReachedAt.ShouldBeNull();
        frank.DomainEvents.OfType<ThresholdReached>().ShouldBeEmpty();
    }

    [Fact]
    public void RecordAssessment_AlreadyAssessed_ChangesNothing_AndRaisesNothing()
    {
        var (frank, reports) = ReportedBy(1);
        frank.RecordAssessment(reports[0], Violates, Assessed).IsSuccess.ShouldBeTrue();
        frank.ClearDomainEvents();

        var again = frank.RecordAssessment(reports[0], DoesNotViolate, Assessed);

        again.IsSuccess.ShouldBeTrue();
        var report = frank.Reports.ShouldHaveSingleItem();
        report.Status.ShouldBe(ReportStatus.Valid);
        report.Assessment.ShouldBe(Violates);
        frank.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void RecordAssessment_UnknownReport_FailsWithNotFound()
    {
        var (frank, _) = ReportedBy(1);

        var recorded = frank.RecordAssessment(ReportId.New(), Violates, Assessed);

        recorded.Errors.ShouldHaveSingleItem().ShouldBeOfType<NotFoundError>();
    }

    private (ReportedUser Frank, List<ReportId> Reports) ReportedBy(int reporters)
    {
        var frank = ReportedUser.Start(_frank);
        var reports = new List<ReportId>();
        for (var i = 0; i < reporters; i++)
        {
            reports.Add(frank.SubmitReport(NewUser(), PostBy(_frank), Insult, Assessed, Now).Value);
        }

        return (frank, reports);
    }

    private static UserId NewUser() => UserId.From(Guid.NewGuid());

    private static PostSnapshot PostBy(UserId author) =>
        new(PostId.From(Guid.NewGuid()), author, "You are all idiots.", Now.AddDays(-1));
}
