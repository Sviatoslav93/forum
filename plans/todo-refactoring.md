# Refactoring to-do

Found in a code review on 2026-12-14. Nothing here is fixed yet. Work through it test first: write a failing
test that shows the problem, then fix it. Suggested order: R1, R2, R5, D1, then the rest.

## Resilience

### R1. A block is lost when the user's row changes at the same moment

- [ ] [BlockAccountHandler.cs](../src/Forum.Identity.Api/Accounts/BlockAccount/BlockAccountHandler.cs)

`UserManager.UpdateAsync` checks the user's concurrency stamp. If a failed sign-in updates the same user between
`FindByIdAsync` and `UpdateAsync`, it returns a `ConcurrencyFailure` result. It does not throw. The handler maps
every failure to `InvalidStateError`. The consumer host dead-letters a failed result at once, without retrying.
So the user reaches the threshold but is never blocked. Anyone who knows their email can cause this by failing
a password on purpose at that moment.

Fix: on `ConcurrencyFailure`, reload the user and try again a few times, or throw so that the consumer host
retries. Test: change the user's concurrency stamp between the load and the update, and assert the block holds.

### R2. Messages that can't be delivered stop the outbox

- [ ] [OutboxRelay.cs](../src/common/Forum.BuildingBlocks.Messaging/Outbox/OutboxRelay.cs)

A message that no queue is bound for stays unprocessed, and every poll takes the oldest 50
(`ORDER BY occurred_at LIMIT 50`). Once 50 of them are at the front, every poll picks the same 50 and the
messages behind them are never sent. A broker nack is worse: it is not a return, so it throws. That rolls back
the whole batch and fails the same way every second.

Fix: add `attempts` and `next_attempt_at` to `outbox_messages`, back off per message, and leave messages that
are waiting out of the batch. Handle each message on its own, so that one failure doesn't throw the batch
away. Needs a migration in every service that uses the outbox.

### R3. The language model is called while a database transaction is open

- [ ] [ReportSubmittedConsumer.cs](../src/Forum.Moderation.Api/Features/AssessReport/ReportSubmittedConsumer.cs)
- [ ] [IntegrationEventDispatcher.cs](../src/common/Forum.BuildingBlocks.Messaging/Consumers/IntegrationEventDispatcher.cs)

The dispatcher opens a transaction and inserts the inbox row before it calls the consumer. The consumer then
waits up to 3 minutes (`AssessorSetup.Timeout`) for the model and holds a pooled connection the whole time. If
the database has a short outage, the execution strategy runs the delegate again and calls the model a second
time.

Fix: split the work in two. First get the verdict with no transaction open, then record it in a short
transaction. Another option is to let a consumer choose to run outside the dispatcher's transaction.

### R4. A report can stay pending for good

- [ ] [ReportSubmittedConsumer.cs](../src/Forum.Moderation.Api/Features/AssessReport/ReportSubmittedConsumer.cs)

The event goes to the dead-letter queue when the assessor can't be reached on any of its 3 tries, or when the
model gives one answer that is not a verdict. The report then stays `Pending` and nothing tries again.

Fix: a background job that sends `ReportSubmitted` again for reports that have been pending longer than N
minutes. The inbox and the `Pending` check already make that safe.

### R5. Text from the model with a NUL character can't be saved

- [ ] [Assessment.cs](../src/Forum.Moderation.Api/Domain/Reports/Assessment.cs)
- [ ] [LanguageModelReportAssessor.cs](../src/Forum.Moderation.Api/Infrastructure/Assessors/LanguageModelReportAssessor.cs)

`Reason`, `PostContent` and `AuthorName` reject `\0`, because PostgreSQL `text` can't store it. `Assessment`
does not, although its rationale is untrusted output from the model. Such a rationale fails the insert, is
retried 3 times and goes to the dead-letter queue. The assessor also cuts the rationale at 500 characters
without checking for surrogate pairs, unlike `PostView.Shorten`, so it can split an emoji in half.

Fix: reject or strip `\0` in `Assessment.Create`, which D3 covers. Cut the text with the same safe method as
`PostView.Shorten`.

## Duplication

### D1. The optimistic-concurrency retry loop

- [ ] [SubmitReportHandler.cs](../src/Forum.Moderation.Api/Features/SubmitReport/SubmitReportHandler.cs)
- [ ] [ReportSubmittedConsumer.cs](../src/Forum.Moderation.Api/Features/AssessReport/ReportSubmittedConsumer.cs)

Both have their own loop: load the reported user, apply the change, `TrySaveAsync`, and with `MaxAttempts = 10`.
Move the loop into one helper, for example `IReportedUsers.UpdateAsync(userId, Func<ReportedUser, Result<T>>)`,
or a small `ReportedUserUpdater`.

### D2. Truncating times to microseconds

- [ ] `Post.Create`, `ReportedUser.SubmitReport`, `Assessment.Create`

All three compute `now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond))`. Add a `TruncateToMicroseconds()`
extension to `Forum.BuildingBlocks.Domain`.

### D3. Checking text values

- [ ] `PostContent`, `AuthorName`, `Reason`, and `Assessment`, which lacks the check today

Each checks "1 to N characters, not only whitespace, no NUL" on its own. Write one guard that all of them use.
Using it in `Assessment` fixes the first half of R5.

### D4. Building `AssessmentView`

- [ ] [GetReportedUserHandler.cs](../src/Forum.Moderation.Api/Features/GetReportedUser/GetReportedUserHandler.cs)

It builds `AssessmentView` inline. Use the existing `r.Assessment.ToView()` from `ReportViews` instead.

### D5. Loading a reported user for a read

- [ ] `GetMyStandingHandler`, `GetReportedUserHandler`

Both run the same `AsNoTracking().Include(u => u.Reports).SingleOrDefaultAsync(...)`. Move it into `ReportViews`,
next to `LoadSnapshotsAsync`.

### D6. `CurrentUser.FindUserId` (optional)

- [ ] Discussions and Moderation, `Infrastructure/Auth/CurrentUser.cs`

The two are the same except for the `UserId` type. Keeping one per bounded context is acceptable. It could
instead be one generic method over `IStronglyTypedId<T>` in `Forum.BuildingBlocks.Api`.

### D7. Endpoint code that repeats (optional)

- [ ] 5 endpoints

They repeat two things: "no usable `sub` gives 401", and "a successful result gives Ok or Created, a failed one
gives `ToProblem()`". A small helper could do this. Leaving it as it is costs little.

## Minor

- [ ] The comment in [Discussions UserBlockedConsumer.cs](../src/Forum.Discussions.Api/Features/OnUserBlocked/UserBlockedConsumer.cs)
  says "no inbox is needed", but the dispatcher always writes an inbox row. Correct the comment.
- [ ] The inbox key uses `typeof(TConsumer).Name`
  ([ConsumerRegistry.cs](../src/common/Forum.BuildingBlocks.Messaging/Consumers/ConsumerRegistry.cs)). If a
  consumer class is renamed, messages still in flight are no longer recognised as duplicates. Use a name that
  doesn't change, set when the consumer is registered.
- [ ] [RabbitMqConsumerHost.cs](../src/common/Forum.BuildingBlocks.Messaging/Consumers/RabbitMqConsumerHost.cs):
  the `Task.Delay` in the start loop's `catch` throws `OperationCanceledException` out of `ExecuteAsync` on
  shutdown. The relay returns cleanly; do the same here.
