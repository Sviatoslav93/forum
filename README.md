# Forum

A forum application where logged-in users post messages. Customer support needs a reporting feature to help identify inappropriate content.

## Features

- **Posting**: logged-in users create and read messages.
- **Content reporting**: a user reports another user by citing one of their posts and giving a reason. Each user can report another user only once. When five different users have reported someone, the account is blocked: it can no longer sign in, post or report. Customer support can read the reports about any user.
- **AI assessment of reports** (the optional extension): a local language model (Ollama, `qwen2.5:7b`) checks each reported post against five [forum rules](docs/forum-rules.md). Only reports about a post that breaks a rule count toward the five.

## Architecture

The application is built as .NET microservices and follows these principles:

- **Domain-Driven Design (DDD)**: each service owns a bounded context with its own domain model.
- **CQRS**: commands that change state are separate from queries that read it.
- **Event-driven**: services communicate through integration events, not direct calls.
- **Test-Driven Development (TDD)**: behaviour is driven by tests first.
- **Result pattern**: expected user errors are returned as `Result` values ([Sviatoslav93.FunctionalPrimitives](https://www.nuget.org/packages/Sviatoslav93.FunctionalPrimitives)), not thrown as exceptions.

![Prototype architecture: the Angular SPA talks to the BFF, which proxies to the Identity, Discussions and Moderation services; each service has its own PostgreSQL database, the services exchange integration events over RabbitMQ, and Moderation asks a local Ollama model to assess reported posts](docs/architecture.svg)

This diagram shows the prototype. The full design, with the services the prototype leaves out, the main flows and the trade-offs, is in [docs/system-design.md](docs/system-design.md).

The diagram's source is [docs/architecture.excalidraw](docs/architecture.excalidraw); open it in [Excalidraw](https://excalidraw.com) or the VS Code Excalidraw extension. After editing it, export it again to `docs/architecture.svg` (Export image → SVG, with the background on).

## Repository layout

```
src/
  Forum.AppHost/              Aspire AppHost: starts everything below
  common/
    Forum.BuildingBlocks.*/   DDD and CQRS building blocks; messaging (outbox, relay, inbox, RabbitMQ consumers);
                              the HTTP API setup the services share (JWT auth, problem responses, OpenAPI)
    Forum.Contracts/          integration events (the published language)
    Forum.ServiceDefaults/    telemetry, health checks, service discovery
  Identity/
    Forum.Identity.Api/       OpenID Connect server (OpenIddict + ASP.NET Core Identity, PostgreSQL); blocks accounts
  Discussions/
    Forum.Discussions.Api/    posts: create and list, deny blocked authors (PostgreSQL)
  Moderation/
    Forum.Moderation.Api/     reports: submit a report, count distinct reporters, detect the blocking threshold (PostgreSQL)
  Frontend/
    Forum.Bff/                backend for frontend: session cookie (tokens kept in Redis), sign-in, CSRF check, API proxy (YARP)
    forum-client/             Angular + PrimeNG single-page app
tests/                        unit tests, and integration tests on Testcontainers PostgreSQL, RabbitMQ and Redis;
                              tests/common/Forum.Testing holds the fixtures they share
docs/                         system design (system-design.md), forum rules (forum-rules.md), architecture diagram, glossary,
                              how the AI agent was used (ai-workflow.md), and the interview demo script (interview-demo.md)
```

### Integration events

Services never call each other. They exchange integration events (`Forum.Contracts`) over RabbitMQ, through `Forum.BuildingBlocks.Messaging`:

- **Outbox.** A service saves the events its aggregates raise into its own `outbox_messages` table, in the same transaction as the change. So an event is published if and only if the change commits.
- **Relay.** A background service in each publisher sends unpublished outbox rows to the topic exchange `forum.events`, with the contract's type name as the routing key. Publisher confirms are on. Messages are mandatory: a message that no queue is bound for stays in the outbox and is sent again later, so it is not lost when its consumer has not started yet. Delivery is at least once.
- **Consumers.** Each service has one durable queue named after it, bound to the events it consumes. A consumer runs in the same transaction as an `inbox_messages` row keyed by the event ID, so a redelivered event is handled once.
- **Failures.** A consumer that returns a failed `Result` sends the message to the service's dead-letter queue (`<service>.dlq`). An exception may be transient: the consumer host tries the message again after 1 s and 2 s, and dead-letters it if all 3 attempts throw.
- **Tests.** Tests run without a broker. They call `IntegrationEventDispatcher` directly, which goes through the same inbox.

### Sign-in

The browser talks only to the BFF and never holds a token. `/bff/login` and `/bff/register` send the browser to the identity server's own pages, using the authorization code flow with PKCE. The BFF swaps the code for tokens and keeps them in the encrypted, HttpOnly `forum.session` cookie (`SameSite=Strict`). That cookie expires with the one-hour access token, because there are no refresh tokens yet. Every `/api/**` and `/bff/**` call must carry `X-CSRF: 1`. The BFF proxies `/api/posts/**` to Discussions and `/api/reports/**` to Moderation, with `Authorization: Bearer <token>`. `/bff/user` returns the signed-in user's `id` (the token's `sub`), `email` and `expiresAt`.

### Discussions

One project, with its layers kept apart in folders, and each use case as a vertical slice:

```
Domain/           Post (aggregate), PostContent and AuthorName (value objects), ports (IPosts, IBlockedAuthors)
Features/         one folder per use case: its command or query, handler and endpoint
  CreatePost/     POST /api/posts            → 201 { id }
  ListPosts/      GET  /api/posts?limit=20&before=<nextCursor>  → { items, nextCursor }
  CountMyPosts/   GET  /api/posts/mine/count   → { count }  (the caller's posts, for the account page)
  OnUserBlocked/  UserBlockedConsumer: Identity's UserBlocked → the author may no longer post
Infrastructure/   EF Core (PostgreSQL) and the repositories, the caller's UserId; JWT bearer auth, Result → ProblemDetails
                  and OpenAPI come from Forum.BuildingBlocks.Api
openapi.json      the API spec (OpenAPI 3.1), generated by the build
```

- The API spec is [openapi.json](src/Forum.Discussions.Api/openapi.json). The build regenerates it from the endpoints, so commit it with any endpoint change. CI fails if it is out of date. In Development the service also serves it at `/openapi/v1.json`, and the Scalar API reference at http://localhost:5400/scalar (linked as "API reference" in the Aspire dashboard).

- Every endpoint needs an access token from Identity (audience `forum-api`). The author is the token's `sub`, never a field of the request.
- Errors are `Result` values and become problem responses: validation 400, blocked author 403.
- Creating a post writes `PostCreated` to the `outbox_messages` table in the same transaction (transactional outbox), so Moderation can keep its own copy of the post as evidence. Identity's `UserBlocked` arrives on the `discussions` queue.
- A block is enforced here too, not only at Identity, because a blocked user's token stays valid until it expires. Existing posts of a blocked author stay visible.
- The list pages by post ID: IDs are Guid v7, so they grow with time. Paging by ID stays stable while new posts arrive, unlike `OFFSET`. Two posts created in the same millisecond may come out in either order.

### Moderation

Moderation is laid out like Discussions. It decides when enough users have reported someone. It never blocks anyone itself: Identity does that.

```
Domain/           ReportedUser (aggregate) with its Reports; Reason, ReportingPolicy (value objects);
                  PostSnapshot; ports (IReportedUsers, IPostSnapshots, IBlockedUsers)
Features/
  SubmitReport/       POST /api/reports { postId, category, text }  → 201 { id }
  AssessReport/     ReportSubmittedConsumer: has the language model judge a pending report's post (AI assessment on)
  GetReportedUser/  GET  /api/reports/users/{userId}  → { validReporterCount, pendingCount, blockThreshold,
                                                          thresholdReachedAt, reports (with their assessment) }
  GetMyStanding/    GET  /api/reports/me         → the caller's standing: blocked, counts, threshold, and the
                                                   reports about them, without reporters or reason text
  ListMySubmittedReports/  GET /api/reports/submitted  → { items }: the caller's own reports, with whom they
                                                   reported (the cited post's author name) and the verdict
  OnPostCreated/    PostCreatedConsumer: keeps a snapshot of every post, as evidence
  OnUserBlocked/    UserBlockedConsumer: a blocked user may no longer submit reports
Infrastructure/   EF Core (PostgreSQL) and the repositories, as in Discussions;
                  Assessors/: LanguageModelReportAssessor (IReportAssessor over IChatClient, Ollama)
openapi.json      the API spec, generated by the build
```

**Reports are about users, not posts.** A report cites one post as evidence. Moderation looks that post up in its own snapshots and takes the post's author as the reported user. All reports about a user live in one `ReportedUser` aggregate, which enforces the rules:

| Rule | Where it is enforced |
|------|----------------------|
| A user can report another user only once, whatever post they cite. A duplicate is **409**, is not stored, and does not change the count. | `ReportedUser.SubmitReport`, and a unique index on `reports (reported_user_id, reporter_id)` as a backstop |
| A report cites a post by the reported user and gives a reason (Spam, Harassment, HateSpeech or Other, plus 1–500 characters of text). | `PostSnapshot` lookup (404 if unknown), `Reason.Create` (400) |
| No self-reports. | `ReportedUser.SubmitReport` (400) |
| When the number of distinct reporters with a valid report reaches the threshold (`Moderation:BlockThreshold`, default **5**), the aggregate raises `ThresholdReached`. This happens exactly once: `ThresholdReachedAt` is set and never reset. | `ReportedUser.SubmitReport` |
| A blocked user can't submit reports (**403**). | `IBlockedUsers`, fed by `UserBlocked` |
| With AI assessment on, a report is `Pending` and counts only once the model finds that the cited post breaks a forum rule (`Valid`); otherwise it is `Rejected`. | `ReportedUser.RecordAssessment`, `ReportSubmittedConsumer` |

`ThresholdReached` leaves Moderation through the outbox as `UserReportThresholdReached`, in the same transaction as the report (or the assessment) that triggered it.

**AI assessment.** With `Moderation:Assessment:Enabled` (the AppHost sets it when it runs Ollama), a submitted report waits as `Pending`. Moderation publishes `ReportSubmitted` and consumes it itself: `ReportSubmittedConsumer` asks `IReportAssessor` for a verdict on the post and records it, and the 5th distinct `Valid` report reaches the threshold. If the model can't be reached, the message is retried and then dead-lettered, and the report stays `Pending`, so nobody is blocked on a guess. The rules, the prompt and a demo are in [docs/forum-rules.md](docs/forum-rules.md).

**Concurrency.** Two reports about the same user can arrive at the same moment, for example the 5th and the 6th. Each save bumps a `version` column on `reported_users` (optimistic concurrency), so one of them loses. The loser reloads the aggregate and submits again, now seeing the winner's report. That second attempt may count normally, may be a duplicate (409) if it was the same reporter, or may find the threshold already reached. So the count is exact and the event is raised once. A test fires 10 reports in parallel and checks for a count of 10 and exactly one outbox event.

## Prerequisites

- .NET SDK 11.0.100 or a later 11.0.x feature band (pinned in [global.json](global.json))
- Docker (PostgreSQL for the AppHost and for the integration tests)
- Node.js 22+ and npm (Angular client)

## Getting started

```bash
# restore local development tools (CSharpier, dotnet-ef, Husky.Net)
dotnet tool restore

# install the git hooks (once per clone)
dotnet husky install

# build and test
dotnet build Forum.slnx
dotnet test Forum.slnx

# Angular unit tests
cd src/Frontend/forum-client && npm install && npx ng test --watch=false
```

### Blocking an account

```
Client ──POST /api/reports──▶ BFF ──▶ Moderation   5th distinct reporter: UserReportThresholdReached
                                         │ outbox → forum.events
                                         ▼
                                      Identity      lockout forever; UserBlocked
                                         │ outbox → forum.events
                         ┌───────────────┴───────────────┐
                         ▼                               ▼
                    Discussions                      Moderation
                 posting → 403                     reporting → 403
```

Identity's `BlockAccountOnThresholdConsumer` locks the account (`LockoutEnd = DateTimeOffset.MaxValue`) and writes `UserBlocked` to its outbox in the same transaction. From then on the identity server refuses to sign the user in or issue tokens. Blocking an account that is already blocked does nothing and publishes nothing, so a redelivered event is harmless.

### Reporting in the client

Every post by someone else has a "More actions" (⋯) menu with **Report**. The dialog shows the post, a reason category and a text of up to 500 characters. Success shows a "Report sent" toast. The service's answer for a second report ("You have already reported this user."), a blocked reporter or an unknown post appears in the dialog. Your own posts have no menu.

## Assumptions

The task statement leaves these open. The choices below are the ones the code implements.

- **A1. A report is about the author of the cited post.** The client sends only `postId`. Moderation finds the author from its own copy of the post, so a client can't report someone with a post they didn't write.
- **A2. Blocking is permanent.** It is an Identity lockout until `DateTimeOffset.MaxValue`, and sign-in and token issuance are refused. An access token issued before the block stays valid for up to an hour (there are no refresh tokens), but Discussions and Moderation refuse the user as soon as `UserBlocked` reaches them. A blocked user's existing posts stay visible.
- **A3. Reports submitted before a block still count.** A blocked user can't submit new reports.
- **A4. A post can be reported once Moderation has received its `PostCreated` event.** Until then the API answers 404. The system is eventually consistent, usually within a second.
- **A5. With AI assessment on, only reports the model finds valid count.** The model judges the cited post against all forum rules; the reporter's category is context only. Without it (`Moderation:Assessment=false`, and in tests), every report counts at once. There is no human review step. The threshold is configurable (`Moderation:BlockThreshold`, default 5), and reaching it raises the event once.
- **A6. Reports never expire and can't be withdrawn.**
- **A7. Any signed-in user can read the reports about a user** (`GET /api/reports/users/{userId}`, without the reporters' identities). The prototype has no customer-support role yet.
- **A8. A rejected report still uses up the reporter's one report about that user.** The one-report rule counts every stored report, whatever its status, so a reporter can't keep citing other posts until the model agrees.
- **A9. A report the model can't assess stays `Pending`.** It doesn't count, and nobody is blocked on a guess. The message waits in `moderation.dlq` for someone to look at it.

## Tests

The rules of the task have tests at each level:

| Rule | Tests |
|------|-------|
| A duplicate report doesn't count | `ReportedUserTests` (domain), `SubmitReportHandlerTests`, `ReportsApiTests` (409 with an unchanged count; five duplicates from one reporter count once; one reporter twice at once counts once) |
| Five distinct reporters block the account | `ReportedUserTests` (the event is raised on the 5th and only once), `ReportsApiTests` (four reporters publish nothing; the 5th writes `UserReportThresholdReached` to the outbox once), `AccountBlockingTests` (Identity locks the account, refuses sign-in and publishes `UserBlocked`) |
| Concurrent reports count exactly | `ReportsApiTests`: 10 reporters in parallel → a count of 10 and exactly one outbox event |
| With AI assessment, only valid reports count | `ReportAssessmentTests` (pending doesn't count; the 5th valid assessment reaches the threshold once; a rejected report still blocks a second report), `ReportSubmittedConsumerTests`, `LanguageModelReportAssessorTests` (bad or injected answers aren't verdicts), `AssessedReportsApiTests` (five violations → one threshold event; four and one rejected → none) |

Before each release, run the manual [smoke tests](test-cases/smoke-tests.md) against the running app: sign-up and sign-in, posting, reporting, and blocking after five reports.

## Run it

```bash
dotnet run --project src/Forum.AppHost
```

This starts PostgreSQL, RabbitMQ, Redis (the BFF's session store), Ollama with the `qwen2.5:7b` model, Identity (http://localhost:5300), Discussions (http://localhost:5400), Moderation (http://localhost:5500), the BFF (http://localhost:5200) and the Angular dev server. Open **http://localhost:4200**. The first run downloads the model (about 4.7 GB). Ollama uses the GPU by default; without the NVIDIA container runtime, add `-- Ollama:Gpu=false` (slower), or `-- Moderation:Assessment=false` to run without AI assessment. The dev server proxies `/bff`, `/api` and the OpenID Connect callbacks to the BFF.

Demo accounts are seeded in Development and all use the password `forum-demo`: `alice@forum.test`, `bob@forum.test`, `carol@forum.test`, `dave@forum.test`, `erin@forum.test` and `frank@forum.test`. You can also register a new account.

`npm run build` in `src/Frontend/forum-client` writes the production build to `src/Frontend/Forum.Bff/wwwroot`. The BFF serves it from there.

## Development tools

Local tools are versioned in [.config/dotnet-tools.json](.config/dotnet-tools.json):

| Tool       | Usage                       | Purpose                  |
|------------|-----------------------------|--------------------------|
| CSharpier  | `dotnet csharpier format .` | Code formatting          |
| dotnet-ef  | `dotnet ef migrations add`  | EF Core migrations       |
| Husky.Net  | `dotnet husky install`      | Git hooks                |

Run `dotnet csharpier check .` to check formatting without changing files.

The Angular client is formatted with Prettier ([.prettierrc](src/Frontend/forum-client/.prettierrc)): run `npm run format` or `npm run format:check` in [src/Frontend/forum-client](src/Frontend/forum-client).

The pre-commit hook ([.husky/](.husky/)) runs `dotnet csharpier check` on the staged `.cs` files and `prettier --check` on the staged client files, the same checks CI runs, and blocks the commit if any of them is not formatted. Fix it with `dotnet csharpier format .` or `npm run format` and stage the result. The Prettier check needs `npm ci` in the client folder first. Skip the hook once with `git commit --no-verify`.

Package versions are managed centrally in [Directory.Packages.props](Directory.Packages.props), and shared build settings are in [Directory.Build.props](Directory.Build.props).

## Contributing

The repo follows Git Flow: work goes into `develop`, releases reach `main` through `release/X.Y.Z` branches. See [CONTRIBUTING.md](CONTRIBUTING.md) for branch naming, commit messages and the pull request process.
