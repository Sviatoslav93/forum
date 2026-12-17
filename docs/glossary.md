# Forum: glossary (ubiquitous language)

Status: **draft, round 1**. Architecture diagram: [architecture.excalidraw](architecture.excalidraw).

This glossary lists every domain term we use, grouped by bounded context. The same word can mean different things in different contexts. That is expected in DDD, and each such case is marked with ⚠️.

How to use it:

- **Code uses these names.** The *Code* column gives the type, member or value name. If code and glossary disagree, fix one of them in the same pull request.
- **Use the *Avoid* words in neither code nor docs.** They are synonyms that would blur the model.
- A new term enters the glossary before it enters the code.

---

## 1. Shared terms (all contexts)

These are the only terms all contexts agree on. The shared kernel (`Forum.Contracts`) holds the integration events. IDs cross context borders as plain `Guid`s; inside, each context wraps them in its own strongly typed ID (for example Discussions' `UserId` and `PostId`).

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **User ID** | `UserId` (per context); `Guid` in contracts | The identity of a person, issued by Identity. Every context refers to people only by this ID. | `AccountId`, `MemberId` |
| **Post ID** | `PostId` (Discussions); `Guid` in contracts | The identity of a post, issued by Discussions. | `MessageId` (that is a messaging term, see §6) |
| **Integration event** | `record ... : IIntegrationEvent` | A fact one context publishes for others, named in the past tense. It is part of the published language. | "message" (too generic), "command" |
| **Blocked** | `UserBlocked` (event) | The fact that Identity has blocked a user. Each context reacts to it in its own way. | "banned", "disabled", "deactivated" |

---

## 2. Identity context (accounts and access)

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Account** | `Account` (aggregate); `IdentityUser` (ASP.NET Core Identity) in the prototype | A registered identity of a person, with a username and a status. | "user entity", "profile" |
| **Username** | `Username` (value object); `IdentityUser.UserName` in the prototype | Unique handle. In the prototype it is the account's email address. | "login", "nickname" |
| **Account status** | `AccountStatus` | `Active` or `Blocked`. The target design adds `Suspended`. | "state" |
| **Active** | `AccountStatus.Active` | The account may log in and act. | "enabled" |
| **Block** (verb) | `Account.Block(...)` (target design); `BlockAccount` (command) in the prototype, run by `BlockAccountOnThresholdConsumer` when `UserReportThresholdReached` arrives | Changes the status to `Blocked` and publishes `UserBlocked`, in one transaction. Idempotent: blocking a blocked account changes nothing and raises no event. In the prototype it sets an Identity lockout that never ends (`LockoutEnd = DateTimeOffset.MaxValue`); `connect/authorize` and `connect/token` refuse blocked accounts (`AccountBlock`). The short lockout after failed passwords is not a block: it only guards the login page. | "ban", "lock", "disable" |
| **Blocked** ⚠️ | `AccountStatus.Blocked` | Here it is an **account status**. The account can no longer get a token. Blocking is permanent in the prototype. | "banned" |
| **Block reason** | `BlockReason` | Target design: why the account was blocked, `ReportThreshold` (automatic) or `ModeratorDecision`. The prototype has only the first trigger and does not store a reason. | |
| **Suspended** | `AccountStatus.Suspended` | Target design only. A block with an end date. | "temp ban" |
| **Token** | `Token` / JWT | Proof of identity for API calls. It carries `sub = UserId`. The browser never holds it: the BFF keeps it in the session (see §6). | "session" (the session is the BFF cookie that holds the token) |
| **Login** | `Login` (command); `Account/Login` page | Proves who the person is with email and password on the identity server, which then issues a token to the BFF through the OpenID Connect code flow with PKCE. Refused for blocked accounts. | "sign in", "authenticate" |
| **Register** | `RegisterUser` (command); `Account/Register` page, reached with `prompt=create` | Creates an account and signs the person in. | "sign up" |

---

## 3. Discussions context (posts and threads)

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Post** | `Post` (aggregate) | A message an author publishes on the forum. | "message" (clashes with messaging), "comment" |
| **Author** | `Post.AuthorId` | The user who wrote a post. Here it is only a `UserId`. Discussions does not model accounts. | "owner", "poster", "creator" |
| **Author name** | `AuthorName` (value object) | The author's display name, copied from the token's `name` claim (the email in the prototype) when the post is created, so the list can show it without asking Identity. Never updated afterwards. | "username" (that is Identity's term) |
| **Post content** | `PostContent` (value object) | The text of a post, 1–5000 characters, not only whitespace, with no NUL (U+0000) characters, which PostgreSQL cannot store. | "body", "text" |
| **Create** (a post) | `CreatePost` (command) | Publish a new post. Denied if the author is blocked. | "send", "write" |
| **Post created** | `PostCreated` (domain event in `Domain.Posts`; integration event in `Forum.Contracts.Discussions`) | The fact that a post was created. The aggregate raises the domain event; the outbox turns it into the integration event, which carries plain IDs and the content. | "post added", "new post" |
| **List** (posts) | `ListPosts` (query) → `PostsPage` of `PostSummary` | One page of posts, newest first. The next page starts before the last post ID of this one (`NextCursor`). | "feed", "timeline" |
| **Delete** (a post) | `DeletePost` (command) | Target design. The author removes their post. It becomes a soft delete with `DeletedAt` set. | "remove" |
| **Blocked author** ⚠️ | `IBlockedAuthors`, `BlockedAuthor` row in table `blocked_authors` (read model) | An author whose `UserBlocked` event has reached Discussions. Such an author may not create posts. Existing posts stay visible. | "banned user" |
| **Block** (an author) | `IBlockedAuthors.BlockAsync`, called by `UserBlockedConsumer` (slice `OnUserBlocked`) | Records a blocked author when `UserBlocked` arrives. Idempotent: a repeated event changes nothing. Discussions never decides a block itself. | "ban" |
| **Thread** / **Topic** | (target design) | A group of posts on one subject. Not modelled in the prototype. | |

---

## 4. Moderation context (trust and safety)

This is the core of the task. Read it carefully: most terms here have exact rules. Implemented in `Forum.Moderation.Api`. `ReportStatus.Pending` and `Rejected`, and recording assessments, are used when AI assessment is on (§5).

### 4.1 People

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Reporter** | `Report.ReporterId` | The logged-in user who submits a report. Always taken from the token, never from the request body. | "complainant", "flagger" |
| **Reported user** | `ReportedUser` (aggregate) | The user a report is about. **Reports are about users, not posts.** | "offender", "accused", "target" |
| **Distinct reporter** | `ValidReporterCount` | One counted reporter. A reporter counts once per reported user, however many posts the reported user has. | "unique report" |

### 4.2 Reports

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Report** | `Report` (entity in `ReportedUser`) | One reporter's complaint about one reported user. It cites one post as evidence and gives a reason. | "flag", "complaint", "ticket" |
| **Submit** (a report) | `ReportedUser.SubmitReport(...)`, `SubmitReport` (command) | A reporter sends a report about a user, citing one of that user's posts and giving a reason. | "file", "create a report", "raise", "flag" |
| **Evidence** | `Report.PostId` + `PostSnapshot` | The post a report cites. It **must be written by the reported user**. | "reported post" (the post is not what is reported) |
| **Reason** | `Reason` (value object) | Why the reporter submits the report: a category plus text of 1–500 characters. Required. | "comment", "description" |
| **Reason category** | `ReasonCategory` | `Spam`, `Harassment`, `HateSpeech`, `Other`. | "type" |
| **Duplicate report** | `Error.Conflict` from `SubmitReport` | A second report from the same reporter about the same reported user, **whatever post it cites**. Rejected, and it does not change the count. | "repeat report" |
| **Self-report** | `Error.Validation` from `SubmitReport` | A report where reporter and reported user are the same. Not allowed. | |

### 4.3 Report lifecycle

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Report status** | `ReportStatus` | `Pending`, `Valid` or `Rejected`. | "state" |
| **Pending** | `ReportStatus.Pending` | Submitted, waiting for assessment. Does not count. Only used when AI moderation is on. | "new", "open" |
| **Valid** | `ReportStatus.Valid` | Counts toward the blocking threshold. Without AI moderation, every submitted report is valid immediately. | "approved", "accepted" |
| **Rejected** ⚠️ | `ReportStatus.Rejected` | Assessed as not breaking any forum rule. Does not count. **It still uses up the reporter's one report** for that user (assumption A8 in the README). Not the same as a *duplicate report*, which is never stored. | "invalid", "declined" |
| **Record assessment** | `ReportedUser.RecordAssessment(...)` | Apply an assessment's verdict to a pending report, making it valid or rejected. | "approve", "review" |

### 4.4 Threshold and blocking policy

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Reporting policy** | `ReportingPolicy` (value object) | The rules for when reports lead to a block. Holds the blocking threshold. | "rules" (clashes with forum rules) |
| **Blocking threshold** | `ReportingPolicy.BlockThreshold`, config `Moderation:BlockThreshold` | The number of distinct reporters with valid reports that triggers blocking. Default **5**. | "limit", "max reports" |
| **Threshold reached** | `ReportedUser.ThresholdReachedAt`, event `UserReportThresholdReached` | The single moment the valid reporter count first meets the threshold. Recorded and **never fires again**. | "user blocked" (Moderation does not block, see below) |
| **Blocked** ⚠️ | `BlockedUsers` (read model) | Here it is a local fact copied from Identity: this user may not submit reports. Reports they submitted before being blocked still count. | |

> Moderation **decides** that the threshold is reached. Identity **blocks** the account. Never say "Moderation blocks the user".

### 4.5 Local copies of other contexts' data

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Post snapshot** | `PostSnapshot` | Moderation's own copy of a post's ID, author and content, built from `PostCreated`. It is kept after the post is deleted, so evidence survives. | "post" (that is the Discussions aggregate) |
| **Blocked users list** | `BlockedUsers` | Moderation's local list of blocked user IDs, built from `UserBlocked`. | |

---

## 5. Content Assessment context (optional AI moderation)

Implemented inside Moderation (`Domain/Reports`, `Features/AssessReport`, `Infrastructure/Assessors`); the target design gives it its own service. Rules, prompt and demo: [forum-rules.md](forum-rules.md).

| Term | Code | Meaning | Avoid |
|------|------|---------|-------|
| **Forum rule** | `ForumRule(Id, Title, Description)`, the set in `ForumRules` | A numbered rule of conduct. Draft set v1: `R1` no harassment or personal attacks, `R2` no hate speech, `R3` no spam or advertising, `R4` no sharing of personal data, `R5` no explicit sexual or violent content. | "policy" (clashes with reporting policy) |
| **Rule set** | `ForumRules.Version`, `Assessment.RulesVersion` | The versioned list of forum rules an assessment was made against. | |
| **Assessment** | `Assessment` (value object) | The verdict for one report: whether the post *violates* a rule, which rule, a short rationale, and the rule set version. | "review", "moderation result", "score" |
| **Violates** | `Assessment.Violates` | True if the evidence breaks at least one forum rule. This makes the report valid. | "is toxic", "flagged" |
| **Rationale** | `Assessment.Rationale` | A short, human-readable explanation of the verdict, kept for support and audit. | "reasoning", "explanation" |
| **Assessor** | `IReportAssessor` | Anything that produces assessments: `LanguageModelReportAssessor` (a local Ollama model through `IChatClient`), a fake in tests, or a human moderator in the target design. | "AI", "classifier", "judge" |

---

## 6. Technical and messaging terms

These are not domain terms, but they show up in docs and code. They are listed so they are not confused with domain words.

| Term | Meaning | Not to be confused with |
|------|---------|-------------------------|
| **Domain event** | A fact raised inside an aggregate, such as `ReportSubmitted` or `ThresholdReached`. It stays inside one context. | Integration event |
| **Integration event** | A fact published to other contexts through the broker, such as `UserReportThresholdReached`. Defined in `Forum.Contracts`. | Domain event |
| **Command** | A request to change state, such as `SubmitReport`. It may fail, and failure comes back as a `Result` error. | Event |
| **Query** | A request to read state, such as `GetReportsForUser`. Never changes state. | |
| **Outbox** | A table (`outbox_messages`) where integration events are saved in the same transaction as the state change. An `OutboxInterceptor` turns the aggregates' domain events into outbox messages on `SaveChanges`. The `OutboxRelay` then publishes them. | |
| **Relay** | `OutboxRelay<TDbContext>`: the background service that publishes unpublished outbox messages to the broker, with publisher confirms, and marks them processed. A message that no queue is bound for stays in the outbox. | |
| **Exchange** | `forum.events`: the RabbitMQ topic exchange every integration event is published to. The routing key is the contract's type name, such as `PostCreated`. | |
| **Queue** | One durable queue per service, named after it (`discussions`, `moderation`, `identity`), bound to the events that service consumes. | |
| **Dead-letter queue** | `<service>.dlq`: where a message goes when its consumer returns a failed `Result`, or throws or returns a `ConflictError` or `TransientError` on all 3 attempts. Someone must look at it; nothing retries it. | "error queue" |
| **Consumer** | `IIntegrationEventConsumer<TEvent>`: the code that reacts to one integration event from another context, such as `UserBlockedConsumer`. Must be idempotent, because events can be delivered more than once. | Command handler |
| **Inbox** | `inbox_messages`: one row per event ID and consumer, written in the consumer's transaction by `IntegrationEventDispatcher`, used to skip redelivered messages. | |
| **Message ID** | The unique ID of one delivered integration event, used for idempotency. | `PostId` (a forum post is a "post", never a "message") |
| **Read model** | A local, query-only copy of data, fed by events, such as `BlockedUsers` or `PostSnapshots`. | Aggregate |
| **Client** | The Angular single-page app in the browser. It talks only to the BFF, never to the services directly. | The user (a person) |
| **BFF** (backend for frontend) | `Forum.Bff`: an ASP.NET Core host with YARP. It serves the Angular build, owns login and logout, keeps the JWT in the session, and proxies `/api/**` to the services with `Authorization: Bearer`: `/api/posts/**` to Discussions, `/api/reports/**` to Moderation. In the prototype it is also the API gateway. | API gateway (shared by all clients; in the target design it sits behind one BFF per client) |
| **Session** | The BFF's server-side session in Redis (`forum:bff:session:<id>`), holding the user's JWT and id token, and expiring with the JWT. The browser holds only `forum.session`, an encrypted HttpOnly cookie (`SameSite=Strict`) with the session's key; logging out deletes the Redis entry, so a copied cookie stops working. The identity server keeps its own sign-in cookie, `forum.identity`. | Token (the JWT inside it) |
| **CSRF header** | `X-CSRF: 1`, which the BFF requires on every `/api/**` and `/bff/**` call (except the `/bff/login` and `/bff/register` navigations) so that other sites cannot use the session cookie. | |
| **Entity** | `Entity<TId>` (`Forum.BuildingBlocks.Domain`): an object with identity. Two entities are equal when their type and ID match. | Value object |
| **Aggregate root** | `AggregateRoot<TId>`: the entity that guards an aggregate's rules and raises its domain events with `Raise(...)`. | |
| **Value object** | An immutable `record` with no identity, built by a `Create(...)` that returns a `Result`. There is no base class. | Entity |
| **Strongly typed ID** | A `readonly record struct` that wraps a `Guid` and implements `IStronglyTypedId<TSelf>`, such as `ReportId`. | A raw `Guid` |
| **Result error kinds** | `Validation` → 400, `NotFound` → 404, `Forbidden` → 403, `Conflict` → 409. | Exceptions (not used for expected failures) |

---

## 7. Same word, different meaning

| Word | Identity | Discussions | Moderation |
|------|----------|-------------|------------|
| **Blocked** | The account's status. Authoritative. | The author may not create posts (local copy). | The reporter may not submit reports (local copy). |
| **User** | `Account` | `Author` | `Reporter` or `ReportedUser` |
| **Post** | (not used) | `Post` aggregate. Can be deleted. | `PostSnapshot`: evidence, kept for good. |
| **Rule** | (not used) | (not used) | `ReportingPolicy`: when reports lead to a block. In Content Assessment, `ForumRule`: what content is allowed. |
