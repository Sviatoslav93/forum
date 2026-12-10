# Moderation service: reports, threshold, and blocking end to end

## Context

The task (plans/main-task.pdf) asks for three things:

1. A user can report another user only once.
2. Each report cites a post by the reported user and gives a reason.
3. Five distinct reporters block the account.

What exists today:

- The glossary (§4) already designs the Moderation context: `ReportedUser`, `Report`, `Reason`, `ReportingPolicy`, `PostSnapshot`, `BlockedUsers` and `UserReportThresholdReached`.
- The **code** has none of it, and **no message broker exists**. Discussions writes `outbox_messages` that nothing publishes. Its `UserBlockedConsumer` is only called from tests.
- Identity can refuse a blocked account (`Auth/AccountBlock.cs`, checked in `ConnectEndpoints`), but nothing ever sets a block.

The goal is that five reports in the running app really block the account. That requires:

- the Moderation service;
- a broker that delivers the events between services;
- Identity acting on the threshold event.

### Decisions made with the user

- **Full scope.** Moderation, RabbitMQ with a thin in-house messaging layer, and Identity blocking on the event. Plus a BFF route, an Angular "Report" action, Postman and run-forum updates.
- **Evidence check.** Moderation checks the cited post against its local `PostSnapshot`, built from `PostCreated`. It makes no synchronous call to Discussions.
- **Messaging.** A new `src/common/Forum.BuildingBlocks.Messaging` on `Aspire.RabbitMQ.Client`. No MassTransit or Wolverine.
- **AI assessment stays out.** Every report is `Valid` when filed. `ReportStatus.Pending` and `Rejected` are left for a later slice.
- **Four stacked PRs**, merged in order. Every PR is test-first, passes `dotnet csharpier check .`, builds, and passes its tests.

| # | Branch | PR title |
|---|--------|----------|
| 1 | `feat/messaging-rabbitmq` | `feat(messaging): deliver integration events over RabbitMQ` |
| 2 | `feat/moderation-service` | `feat(moderation): file reports and detect the blocking threshold` |
| 3 | `feat/identity-block-account` | `feat(identity): block accounts that reach the report threshold` |
| 4 | `feat/report-ui` | `feat(frontend): report a user from a post` |

---

## PR 1: Messaging building block and RabbitMQ

### New project `src/common/Forum.BuildingBlocks.Messaging`

It references `Forum.Contracts`, `Forum.BuildingBlocks.Domain`, EF Core Relational, Npgsql and `Aspire.RabbitMQ.Client`. Register it in `Forum.slnx` under `/src/common/`.

```
Outbox/  OutboxMessage + OutboxMessageConfiguration   (moved from Discussions, same table/columns)
         OutboxInterceptor                            (moved; maps via IIntegrationEventMapper)
         IIntegrationEventMapper                      (IIntegrationEvent? From(IDomainEvent)), one per service
         OutboxRelay<TDbContext> : BackgroundService
Inbox/   InboxMessage + configuration                 (table inbox_messages, PK (message_id, consumer))
Consumers/ IntegrationEventDispatcher<TDbContext>     (deserialize -> scope -> inbox -> IIntegrationEventConsumer<T>)
           RabbitMqConsumerHost : BackgroundService
Topology.cs                                           (exchange name, queue naming, routing key = contract type name)
MessagingSetup.cs   builder.AddMessaging<TDbContext>("discussions", m => m.Consume<UserBlocked, UserBlockedConsumer>())
ModelBuilderExtensions.cs  modelBuilder.ApplyMessaging()  (outbox + inbox configurations)
```

**Topology.** One durable topic exchange, `forum.events`. The routing key is the contract's type name, for example `PostCreated`.

- Each service has one durable queue, named after the service (for example `moderation`), with one binding per consumed event.
- Each queue has a dead-letter queue, `<service>.dlq`, reached through the `forum.events.dlx` exchange.
- `Topology` declares all of this when the service starts.

**Relay** (`OutboxRelay<TDbContext>`):

- Every second it reads up to 50 rows where `processed_at IS NULL`, using `ORDER BY occurred_at ... FOR UPDATE SKIP LOCKED` inside a transaction.
- It publishes each row as a persistent message: `MessageId = id`, `Type = type`, body = payload. Publisher confirms are on, and `mandatory: true` is set.
- If a message comes back unroutable, the relay leaves it unprocessed and logs it. So an event is never lost just because the consumer's queue is not declared yet. This covers the first start order in Aspire.
- When the publish is confirmed, it sets `processed_at`.

**Consumer path** (`RabbitMqConsumerHost` with `IntegrationEventDispatcher`):

1. Look up the CLR type by the `Type` header in the registry that `Consume<,>()` builds.
2. Deserialize the body with `JsonSerializerOptions.Web`.
3. Open a DI scope and a database transaction.
4. Insert the inbox row `(message_id, consumer)`. On a conflict, the message is a duplicate: ack it and skip it.
5. Call the consumer, then commit and ack.

How failures are handled:

| Outcome | Action |
|---------|--------|
| The consumer returns a failed `Result` | Nack without requeue, so the message goes to the DLQ. Log the errors. |
| The consumer throws, and the message was not redelivered | Nack with requeue. |
| The consumer throws on a redelivery | Nack without requeue, to the DLQ. |

**Tests** call `DispatchAsync` directly, so `factory.DeliverAsync<TEvent>()` keeps working through the real inbox path.

### Other changes

- **Packages** in `Directory.Packages.props`:
  - `Aspire.Hosting.RabbitMQ` 17.0.1
  - `Aspire.RabbitMQ.Client`, at the version that matches Aspire 17 (check with the dotnet-inspect skill)
  - `Microsoft.EntityFrameworkCore.Relational`
  - `Testcontainers.RabbitMq` 4.17.0
- **AppHost** (`src/Forum.AppHost/AppHost.cs`): `var messaging = builder.AddRabbitMQ("messaging").WithManagementPlugin().WithDataVolume();`. Every service gets `.WithReference(messaging).WaitFor(messaging)`.
- **Discussions:**
  - Delete `Infrastructure/Outbox/OutboxInterceptor.cs` and `OutboxMessage.cs`; they move to the shared project.
  - `IntegrationEvents` becomes `DiscussionsIntegrationEventMapper : IIntegrationEventMapper`.
  - `DiscussionsDbContext` calls `ApplyMessaging()`.
  - Add a migration `AddInbox`. The outbox table must stay unchanged; check that the migration touches only `inbox_messages`.
  - `FeatureSetup` drops the "nothing delivers events yet" comment and registers `UserBlockedConsumer` with `Consume<UserBlocked, UserBlockedConsumer>()`.
  - Placeholder config for the `messaging` connection string under `GetDocument.Insider`, so the OpenAPI build does not break.
- **Tests:**
  - New `tests/common/Forum.BuildingBlocks.Messaging.IntegrationTests`, using Testcontainers Postgres and RabbitMQ:
    - The relay publishes and sets `processed_at`.
    - An unroutable message stays pending.
    - The same `EventId` delivered twice calls the consumer once.
    - A failed `Result` sends the message to the DLQ.
  - Discussions integration tests:
    - The factory overrides the hosted services: relay and consumer host off, the dispatcher used directly.
    - The existing tests stay green.

---

## PR 2: Moderation service

The project is `src/Moderation/Forum.Moderation.Api`, laid out like Discussions:

- `Domain/`, `Features/<Slice>/`, `Infrastructure/{Auth,Http,Persistence}`
- `openapi.json` and Scalar
- port **5500** in `launchSettings.json`
- connection strings `moderation-db` and `messaging`

The tests are `tests/Moderation/Forum.Moderation.Api.Tests` and `tests/Moderation/Forum.Moderation.Api.IntegrationTests`.

**Copy, don't share yet.** Copy these from Discussions: `AuthSetup`, `CurrentUser`, `ErrorResults`, `OpenApiSetup`, and the test fixtures (`TestTokens`, `PostgresContainerFixture`, the factory). Moving them to `common/` is a follow-up. Two copies is still cheaper than a premature abstraction.

### Domain (`Domain/`)

| Type | Shape and rules |
|------|-----------------|
| `UserId`, `PostId`, `ReportId` | `readonly record struct : IStronglyTypedId<T>`. `ReportId.New()` uses `Guid.CreateVersion7()`. |
| `Reason` | A record `(ReasonCategory Category, string Text)`. `Create` gives a `ValidationError` for an undefined category, or for text that is not 1–500 characters or is only whitespace. |
| `ReasonCategory` | An enum: `Spam`, `Harassment`, `HateSpeech`, `Other`. Stored as a string. |
| `ReportStatus` | An enum: `Valid` (and `Pending` and `Rejected`, reserved and unused). |
| `ReportingPolicy` | A record `(int BlockThreshold)`. `Create` requires a value of at least 1. It is bound from `Moderation:BlockThreshold`, default 5. |
| `PostSnapshot` | A read-model record `(PostId, UserId AuthorId, string Content, DateTimeOffset CreatedAt)`. |
| `Report` | An entity: `ReportId`, `UserId ReporterId`, `PostId`, `Reason`, `ReportStatus`, `FiledAt`. |
| `ReportedUser` | `AggregateRoot<UserId>`, where the ID is the reported user's ID. It holds `IReadOnlyList<Report> Reports`, `DateTimeOffset? ThresholdReachedAt` and `int ValidReporterCount`. |
| Domain events | `ReportFiled(ReportId, ReporterId, ReportedUserId, PostId)` stays internal. `ThresholdReached(UserId, int ValidReporterCount, int Threshold, DateTimeOffset At)`. |
| Ports | `IReportedUsers` (`FindAsync`, `SaveAsync`), `IPostSnapshots` (`FindAsync`, `AddAsync`), `IBlockedUsers` (`IsBlockedAsync`, `BlockAsync`). |

`ReportedUser.FileReport(UserId reporter, PostSnapshot evidence, Reason reason, ReportingPolicy policy, DateTimeOffset now) : Result<ReportId>` applies these rules in order:

1. If `evidence.AuthorId != Id`, return `ValidationError` ("The post must be written by the reported user"). This guards the invariant even though the handler derives the reported user from the post.
2. If `reporter == Id`, return `ValidationError`, because a user may not report themselves.
3. If `Reports` already has a report from `reporter`, return `ConflictError`. This applies whatever post is cited, and the count does not change. This is requirement 1.
4. Otherwise, add `Report(Valid)` and raise `ReportFiled`.
5. If `ThresholdReachedAt is null` and `ValidReporterCount >= policy.BlockThreshold`, set `ThresholdReachedAt = now` and raise `ThresholdReached`. This fires **once**, never again.

A static `ReportedUser.Start(UserId)` creates an empty aggregate the first time someone reports that user.

### Slices (`Features/`)

**`FileReport`** is `POST /api/reports`.

- The body is `{ postId, category, text }`. The reporter is the token's `sub`, never a body field. The reported user is the post's author (assumption A1).
- It returns 201 `{ reportId }`, or 400, 401, 403, 404 or 409.

The handler `FileReportHandler : ICommandHandler<FileReportCommand, ReportId>` does this:

1. If `IBlockedUsers.IsBlockedAsync(reporter)` is true, return `ForbiddenError`.
2. Build `Reason.Create(...)` and collect its errors.
3. If `IPostSnapshots.FindAsync(postId)` finds nothing, return `NotFoundError`. That covers an unknown post, and a post that has not been replicated yet.
4. Load the `ReportedUser` with `FindAsync(snapshot.AuthorId)`, or create it with `ReportedUser.Start`.
5. Call `FileReport(...)` with the policy from `IOptions<ModerationOptions>` and the time from `TimeProvider`.
6. Call `SaveAsync`. The outbox interceptor writes `UserReportThresholdReached` in the same transaction.

**Concurrency.** This is the key point for the interview, because two reports can arrive at the same time for the same user.

- **Optimistic lock.** `reported_users` has a concurrency token (Npgsql `xmin`), so every report updates the aggregate row. A new aggregate is an `INSERT` on the primary key.
- **Retry.** `SaveAsync` turns a `DbUpdateConcurrencyException`, or a primary-key violation on a first insert, into a `ConcurrencyConflict` result. The handler then reloads and tries again, up to 3 times, before returning `ConflictError("Please retry")`.
- **Database backstop.** A unique index on `reports(reported_user_id, reporter_id)` stops duplicates even if the domain check is bypassed. A violation of it becomes a `ConflictError`.

Together these guarantee two things:

- the count is exact;
- `ThresholdReached` is raised exactly once, even when the 5th and 6th reports race.

**`GetReportedUser`** is `GET /api/reports/users/{userId}`.

- It returns `{ userId, validReporterCount, blockThreshold, thresholdReachedAt, reports: [{ reportId, postId, category, text, status, filedAt }] }`.
- Reporter IDs are left out, to protect reporters.
- It is for support and for the demo. Every logged-in user can call it in the prototype, because there is no support role yet (documented as a limitation).
- It returns 404 if the user has never been reported.

**Consumers:**

- **`OnPostCreated/PostCreatedConsumer`** adds a `PostSnapshot` with `INSERT ... ON CONFLICT DO NOTHING`.
- **`OnUserBlocked/UserBlockedConsumer`** adds to `BlockedUsers` with `ON CONFLICT DO NOTHING`. Reports filed before the block still count (assumption A3).

**Integration event.** The mapper turns the domain event into `Forum.Contracts.Moderation.UserReportThresholdReached(EventId, OccurredAt, UserId, ValidReporterCount, Threshold)`. Its doc comment says that Identity blocks the account.

### Persistence

The DbContext is `ModerationDbContext`. Its tables:

- `reported_users` (`id`, `threshold_reached_at`, `xmin`)
- `reports` (owned by the aggregate; FK `reported_user_id`, unique `(reported_user_id, reporter_id)`)
- `post_snapshots`
- `blocked_users`
- `outbox_messages` and `inbox_messages`, from `ApplyMessaging()`

It has an `InitialCreate` migration and a design-time factory, and applies migrations at startup in Development.

`AddMessaging<ModerationDbContext>("moderation", m => m.Consume<PostCreated, ...>().Consume<UserBlocked, ...>())`

### Wiring

- **AppHost:** add `postgres.AddDatabase("moderation-db", "moderation")` and an `AddDotnetProject("moderation", ...)` with these settings:
  - references `moderation-db` and `messaging`
  - `Auth__Authority`
  - waits for identity
  - a Scalar URL
- **`Forum.slnx`:** add the `/src/Moderation/` and `/tests/Moderation/` folders.

### Tests (written first)

**Domain unit tests** (`ReportedUserTests`):

- A first report is valid, the count is 1, and `ReportFiled` is raised.
- **Duplicate:** the same reporter citing a *different* post returns `ConflictError`, the count stays 1, and no event is raised.
- A self-report returns `ValidationError`.
- Evidence by another author returns `ValidationError`.
- 4 distinct reporters raise no `ThresholdReached`.
- **The 5th distinct reporter raises exactly one `ThresholdReached`.**
- A 6th reporter is counted, but raises no second `ThresholdReached`.
- With `ReportingPolicy(3)`, the threshold is reached at the 3rd reporter.
- `Reason`: boundary cases at 0, 1, 500 and 501 characters, whitespace only, and an undefined category.

**Handler unit tests** (with fakes and `FixedTimeProvider`):

- A blocked reporter gets `ForbiddenError` and nothing is saved.
- An unknown post gets `NotFoundError`.
- Validation errors are collected.
- The handler retries after a concurrency conflict.

**Integration tests** (`ReportsApiTests`, with Testcontainers):

- 401 without a token.
- 201, then a duplicate with another post gives 409.
- An unknown post gives 404.
- **Five reporters lead to exactly one `UserReportThresholdReached` row in `outbox_messages`.**
- **Five reporters posting in parallel** (`Task.WhenAll`) still lead to exactly one outbox event and a count of 5.
- `GET /api/reports/users/{id}` returns the count.
- `UserBlocked` delivered, then that user files a report: 403.
- `PostCreated` delivered twice leaves one snapshot.
- `OpenApiTests`, as in Discussions.

---

## PR 3: Identity blocks the account

- **Messaging:** reference the messaging building block. `ForumIdentityDbContext` calls `ApplyMessaging()`, with a migration `AddMessaging`. Then `AddMessaging<ForumIdentityDbContext>("identity", m => m.Consume<UserReportThresholdReached, BlockAccountOnThresholdConsumer>())`.
- **`Accounts/BlockAccount`** is a command handler `BlockAccountHandler : ICommandHandler<BlockAccountCommand>`. It takes a `UserId` and a `BlockReason.ReportThreshold`. Its steps:
  1. Find the user. If there is none, return `NotFoundError`, which the dispatcher sends to the DLQ and logs.
  2. If `AccountBlock.IsBlockedAsync` is true, return success without raising an event, so blocking is idempotent.
  3. Otherwise, add `OutboxMessage.From(new UserBlocked(...))` to the scoped `ForumIdentityDbContext`, then call `userManager.SetLockoutEndDateAsync(user, AccountBlock.BlockedUntil)`. The user store's `SaveChanges` runs on the same scoped context, so the lockout and the outbox row commit together.
- **`BlockAccountOnThresholdConsumer`** maps the event to the command.
- **Tests** go in `Forum.Identity.Api.IntegrationTests`:
  - Delivering the threshold event blocks the user: `connect/token` then gives `invalid_grant`, and the outbox has one `UserBlocked`.
  - A redelivery, or a second event, adds no second `UserBlocked`.
  - An unknown user returns a failed `Result`.
  - The existing helper at `IdentityWebApplicationFactory.cs:56` can stay.

**Already-issued tokens** stay valid for up to 1 hour, because there are no refresh tokens. Discussions and Moderation refuse a blocked user as soon as `UserBlocked` reaches them, so this is acceptable. It is documented as assumption A2.

---

## PR 4: BFF, Angular, Postman, run-forum, docs

**BFF**

- Add route `reports` to `/api/reports/{**rest}`, with cluster `moderation` at `http://moderation`, in `src/Frontend/Forum.Bff/appsettings.json`. In the AppHost, the BFF gets `.WithReference(moderation).WaitFor(moderation)`.
- `/bff/user` also returns `id` (`sub`), so the client can hide "Report" on the user's own posts. Add a BFF integration test.

**Angular** (`src/Frontend/forum-client/src/app/features/`)

- `reports/reports.api.ts` defines `fileReport({postId, category, text})`.
- `reports/report-dialog.ts` is a PrimeNG `p-dialog` with a category `p-select`, a textarea with a counter up to 500, and Submit.
- `posts/post-item.ts` gets a `⋯` `p-menu` with "Report", shown only when `post.authorId !== auth.user().id`.
- How the dialog shows each outcome:

  | Response | What the user sees |
  |----------|--------------------|
  | 201 | Toast "Report filed" |
  | 409 | "You have already reported this user" |
  | 403 | "Your account is blocked" |
  | 404 | "This post isn't available for reporting yet, try again in a moment" |
  | 400 | Field errors, from the existing `core/problem.ts` |

**Postman.** Run the `update-postman` skill to add a "3. Reports" folder, with file, duplicate (409) and get-reported-user.

**run-forum.**

- Add `report <postId> <reporter> [category] [text]` and `reported <userId>` to `driver.mjs`.
- In `SKILL.md`, replace the "Blocking can't be driven yet" note with a demo. In it, frank posts, then alice, bob, carol, dave and erin report him. Frank then cannot get a token or create a post.

**Docs.**

- **README:** architecture, the event flow, how to run and test, and the assumptions below.
- **Glossary:** mark §4 as implemented. Add the topology terms (exchange, DLQ) and the inbox to §6.
- **`docs/architecture.excalidraw`:** add the RabbitMQ box, the Moderation flow, the DLQ, and the outbox relay in each service.

### Assumptions to document in the README

- **A1.** The reported user is the cited post's author. The client sends only `postId`.
- **A2.** Blocking is permanent, and is an Identity lockout until `DateTimeOffset.MaxValue`. Login and token issuance are refused. Existing tokens live for up to 1 hour or less, but Discussions (posting) and Moderation (reporting) deny the user as soon as `UserBlocked` arrives. The user's existing posts stay visible.
- **A3.** Reports filed before a block still count. A blocked user cannot file new reports.
- **A4.** A post becomes reportable once Moderation has received its `PostCreated` event. Until then the API returns 404, because the system is eventually consistent.
- **A5.** Without AI assessment, every report counts immediately. The threshold is configurable (`Moderation:BlockThreshold`, default 5) and fires once.
- **A6.** Reports never expire, and a report cannot be withdrawn.

---

## Verification

1. For each PR:
   ```
   dotnet csharpier check .
   dotnet build Forum.slnx
   dotnet test Forum.slnx
   ```
   Docker must be running for Testcontainers. After an endpoint change, commit the updated `openapi.json`.
2. End to end, with the run-forum skill:
   1. `up`, then `create "buy cheap pills" frank`.
   2. `report <postId>` as alice, bob, carol, dave and erin.
   3. A repeated report by alice gives 409.
   4. `reported <frankId>` shows count 5 and `thresholdReachedAt` set.
   5. Within about a second, `token frank` fails and `create "x" frank` gives 403.
   6. The Aspire dashboard shows traces across the services, and the RabbitMQ management UI shows the queues with empty DLQs.
3. UI: with playwright-cli, as alice, open `⋯ → Report` on frank's post, submit, see the toast, and take a screenshot. Reporting again shows the "already reported" message. Alice's own posts show no Report item.
