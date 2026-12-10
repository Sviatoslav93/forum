using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Features.SubmitReport;
using FunctionalPrimitives.Errors;

namespace Forum.Moderation.Api.Tests.Features;

public sealed class SubmitReportHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeReportedUsers _reportedUsers = new();
    private readonly FakePostSnapshots _postSnapshots = new();
    private readonly FakeBlockedUsers _blockedUsers = new();
    private readonly UserId _alice = UserId.From(Guid.NewGuid());
    private readonly UserId _frank = UserId.From(Guid.NewGuid());
    private readonly PostSnapshot _franksPost;

    public SubmitReportHandlerTests()
    {
        _franksPost = new PostSnapshot(PostId.From(Guid.NewGuid()), _frank, "Buy cheap pills", Now.AddDays(-1));
        _postSnapshots.Snapshots[_franksPost.PostId] = _franksPost;
    }

    [Fact]
    public async Task Handle_Valid_SavesAReportAboutThePostsAuthor()
    {
        var result = await HandleAsync(
            new SubmitReportCommand(_alice, _franksPost.PostId.Value, "Spam", "Pills again.")
        );

        result.IsSuccess.ShouldBeTrue();
        var frank = _reportedUsers.Saved[_frank];
        var report = frank.Reports.ShouldHaveSingleItem();
        report.Id.ShouldBe(result.Value);
        report.ReporterId.ShouldBe(_alice);
        report.PostId.ShouldBe(_franksPost.PostId);
        report.SubmittedAt.ShouldBe(Now);
    }

    [Fact]
    public async Task Handle_BlockedReporter_FailsWithForbidden_AndSavesNothing()
    {
        _blockedUsers.Blocked.Add(_alice);

        var result = await HandleAsync(new SubmitReportCommand(_alice, _franksPost.PostId.Value, "Spam", "Pills."));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ForbiddenError>();
        _reportedUsers.SaveAttempts.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_UnknownPost_FailsWithNotFound()
    {
        var result = await HandleAsync(new SubmitReportCommand(_alice, Guid.NewGuid(), "Spam", "Pills."));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<NotFoundError>();
        _reportedUsers.SaveAttempts.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_NoPostAndInvalidReason_ReportsEveryError()
    {
        var result = await HandleAsync(new SubmitReportCommand(_alice, PostId: null, "Rude", ""));

        result.Errors.Count.ShouldBe(3);
        result.Errors.ShouldAllBe(error => error is ValidationError);
    }

    [Fact]
    public async Task Handle_SecondReportAboutTheSameUser_FailsWithConflict()
    {
        var anotherPost = new PostSnapshot(PostId.From(Guid.NewGuid()), _frank, "More pills", Now);
        _postSnapshots.Snapshots[anotherPost.PostId] = anotherPost;
        await HandleAsync(new SubmitReportCommand(_alice, _franksPost.PostId.Value, "Spam", "Pills."));

        var result = await HandleAsync(new SubmitReportCommand(_alice, anotherPost.PostId.Value, "Spam", "Again."));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ConflictError>();
        _reportedUsers.Saved[_frank].ValidReporterCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_ConcurrentSave_ReloadsAndRetries()
    {
        _reportedUsers.ConflictsToSimulate = 2;

        var result = await HandleAsync(new SubmitReportCommand(_alice, _franksPost.PostId.Value, "Spam", "Pills."));

        result.IsSuccess.ShouldBeTrue();
        _reportedUsers.SaveAttempts.ShouldBe(3);
        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Handle_ConcurrentSaveByTheSameReporter_EndsAsADuplicate()
    {
        // While Alice's first attempt is being saved, another request of hers wins the race.
        _reportedUsers.ConflictsToSimulate = 1;
        _reportedUsers.BeforeSave = users =>
        {
            users.BeforeSave = null;
            var frank = ReportedUser.Start(_frank);
            frank.SubmitReport(_alice, _franksPost, Reason.Create("Spam", "First").Value, Policy, Now);
            users.Store(frank);
        };

        var result = await HandleAsync(new SubmitReportCommand(_alice, _franksPost.PostId.Value, "Spam", "Second"));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ConflictError>();
        _reportedUsers.Saved[_frank].Reports.ShouldHaveSingleItem().Reason.Text.ShouldBe("First");
    }

    [Fact]
    public async Task Handle_KeepsLosingTheRace_GivesUpWithConflict()
    {
        _reportedUsers.ConflictsToSimulate = SubmitReportHandler.MaxAttempts;

        var result = await HandleAsync(new SubmitReportCommand(_alice, _franksPost.PostId.Value, "Spam", "Pills."));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ConflictError>();
        _reportedUsers.SaveAttempts.ShouldBe(SubmitReportHandler.MaxAttempts);
        _reportedUsers.Saved.ShouldBeEmpty();
    }

    private static ReportingPolicy Policy => ReportingPolicy.Create(5).Value;

    private Task<FunctionalPrimitives.Monads.Results.Result<ReportId>> HandleAsync(SubmitReportCommand command) =>
        new SubmitReportHandler(
            _reportedUsers,
            _postSnapshots,
            _blockedUsers,
            Policy,
            new FixedTimeProvider(Now)
        ).HandleAsync(command, CancellationToken.None);
}
