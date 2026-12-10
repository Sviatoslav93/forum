using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Errors;

namespace Forum.Moderation.Api.Tests.Domain;

public sealed class ReportedUserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly ReportingPolicy FiveReporters = ReportingPolicy.Create(5).Value;
    private static readonly Reason Spam = Reason.Create("Spam", "Selling pills in every thread.").Value;

    private readonly UserId _frank = UserId.From(Guid.NewGuid());

    [Fact]
    public void SubmitReport_FirstReport_IsValidAndCounted()
    {
        var frank = ReportedUser.Start(_frank);
        var alice = NewUser();
        var post = PostBy(_frank);

        var submitted = frank.SubmitReport(alice, post, Spam, FiveReporters, Now);

        submitted.IsSuccess.ShouldBeTrue();
        var report = frank.Reports.ShouldHaveSingleItem();
        report.Id.ShouldBe(submitted.Value);
        report.ReporterId.ShouldBe(alice);
        report.PostId.ShouldBe(post.PostId);
        report.Reason.ShouldBe(Spam);
        report.Status.ShouldBe(ReportStatus.Valid);
        report.SubmittedAt.ShouldBe(Now);
        frank.ValidReporterCount.ShouldBe(1);
        frank
            .DomainEvents.ShouldHaveSingleItem()
            .ShouldBe(new ReportSubmitted(submitted.Value, alice, _frank, post.PostId, ReportStatus.Valid));
    }

    [Fact]
    public void SubmitReport_SameReporterCitingAnotherPost_IsADuplicate_AndDoesNotCount()
    {
        var frank = ReportedUser.Start(_frank);
        var alice = NewUser();
        frank.SubmitReport(alice, PostBy(_frank), Spam, FiveReporters, Now).IsSuccess.ShouldBeTrue();
        frank.ClearDomainEvents();

        var duplicate = frank.SubmitReport(alice, PostBy(_frank), Spam, FiveReporters, Now);

        duplicate.Errors.ShouldHaveSingleItem().ShouldBeOfType<ConflictError>();
        frank.Reports.ShouldHaveSingleItem();
        frank.ValidReporterCount.ShouldBe(1);
        frank.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void SubmitReport_ReporterIsTheReportedUser_FailsWithValidation()
    {
        var frank = ReportedUser.Start(_frank);

        var submitted = frank.SubmitReport(_frank, PostBy(_frank), Spam, FiveReporters, Now);

        submitted.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
        frank.Reports.ShouldBeEmpty();
    }

    [Fact]
    public void SubmitReport_PostByAnotherUser_FailsWithValidation()
    {
        var frank = ReportedUser.Start(_frank);

        var submitted = frank.SubmitReport(NewUser(), PostBy(NewUser()), Spam, FiveReporters, Now);

        submitted.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
        frank.Reports.ShouldBeEmpty();
    }

    [Fact]
    public void SubmitReport_FourDistinctReporters_DoesNotReachTheThreshold()
    {
        var frank = ReportedBy(4);

        frank.ValidReporterCount.ShouldBe(4);
        frank.ThresholdReachedAt.ShouldBeNull();
        frank.DomainEvents.OfType<ThresholdReached>().ShouldBeEmpty();
    }

    [Fact]
    public void SubmitReport_FifthDistinctReporter_ReachesTheThresholdOnce()
    {
        var frank = ReportedBy(4);
        frank.ClearDomainEvents();

        frank.SubmitReport(NewUser(), PostBy(_frank), Spam, FiveReporters, Now).IsSuccess.ShouldBeTrue();

        frank.ValidReporterCount.ShouldBe(5);
        frank.ThresholdReachedAt.ShouldBe(Now);
        frank
            .DomainEvents.OfType<ThresholdReached>()
            .ShouldHaveSingleItem()
            .ShouldBe(new ThresholdReached(_frank, ValidReporterCount: 5, Threshold: 5, Now));
    }

    [Fact]
    public void SubmitReport_SixthDistinctReporter_IsCounted_ButDoesNotReachTheThresholdAgain()
    {
        var frank = ReportedBy(5);
        frank.ClearDomainEvents();

        frank.SubmitReport(NewUser(), PostBy(_frank), Spam, FiveReporters, Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();

        frank.ValidReporterCount.ShouldBe(6);
        frank.ThresholdReachedAt.ShouldBe(Now);
        frank.DomainEvents.OfType<ThresholdReached>().ShouldBeEmpty();
    }

    [Fact]
    public void SubmitReport_ThresholdOfThree_IsReachedByTheThirdReporter()
    {
        var policy = ReportingPolicy.Create(3).Value;
        var frank = ReportedUser.Start(_frank);

        for (var i = 0; i < 3; i++)
        {
            frank.SubmitReport(NewUser(), PostBy(_frank), Spam, policy, Now).IsSuccess.ShouldBeTrue();
        }

        frank.DomainEvents.OfType<ThresholdReached>().ShouldHaveSingleItem().Threshold.ShouldBe(3);
    }

    [Fact]
    public void SubmitReport_TruncatesTheTimeToMicroseconds()
    {
        var frank = ReportedUser.Start(_frank);

        frank.SubmitReport(NewUser(), PostBy(_frank), Spam, FiveReporters, Now.AddTicks(7)).IsSuccess.ShouldBeTrue();

        frank.Reports.ShouldHaveSingleItem().SubmittedAt.ShouldBe(Now);
    }

    private ReportedUser ReportedBy(int reporters)
    {
        var frank = ReportedUser.Start(_frank);
        for (var i = 0; i < reporters; i++)
        {
            frank.SubmitReport(NewUser(), PostBy(_frank), Spam, FiveReporters, Now).IsSuccess.ShouldBeTrue();
        }

        return frank;
    }

    private static UserId NewUser() => UserId.From(Guid.NewGuid());

    private static PostSnapshot PostBy(UserId author) =>
        new(PostId.From(Guid.NewGuid()), author, "Buy cheap pills", Now.AddDays(-1));
}
