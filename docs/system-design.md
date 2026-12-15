# System design: content reporting and account blocking

This is the design for Part 1 of the task. It describes the **target design**, the one I would build for a real forum, and compares it with the **prototype** in this repository. Most of it is deliberately overengineered, so there is something to discuss. [§10](#10-prototype-vs-target-design) lists which parts the prototype implements.

Names follow the [glossary](glossary.md). The prototype's own architecture is in the [README](../README.md#architecture).

## 1. The problem

Logged-in users post messages. Customer support needs reports to find inappropriate content. The rules:

1. A user can report another user **only once**, whatever post they cite. A duplicate does not change the count.
2. Every report cites **a post by the reported user** and gives **a reason**.
3. When **five different users** have reported a user, the account is **blocked**.
4. *(Optional)* An AI checks each report against the forum rules. Only reports it accepts count toward the five.

Non-functional assumptions for the target design:

| Concern | Assumption |
|---------|------------|
| Scale | Millions of users, thousands of posts a minute, reports far less frequent (around 1% of posts). Reads far outnumber writes. |
| Correctness | The count must be **exact**: a duplicate never counts, and a user is blocked **exactly once**, also when reports arrive at the same moment. |
| Latency | Submitting a report answers immediately. The block may lag by seconds. A blocked user must lose access within seconds, not when their token expires. |
| Availability | Reporting must not depend on Discussions or Identity being up. Posting must not depend on Moderation being up. |
| Auditability | Support must see who was blocked, why and on which evidence, even after the post is edited or deleted. |

## 2. Key ideas

- **Reports are about users, not posts.** The post is *evidence*. This follows from rule 1 ("regardless of how many posts"), and it makes "one report per reporter" an invariant of a single aggregate, `ReportedUser`.
- **Moderation decides, Identity enforces.** Moderation only says that the threshold has been reached (`UserReportThresholdReached`). Identity owns accounts and blocks them, and every other context reacts to `UserBlocked` in its own way. No service reaches into another's data.
- **Events, not calls, between services.** Each service keeps local copies (read models) of the facts it needs from others: Moderation keeps `PostSnapshot`s and blocked users, and Discussions keeps blocked authors. The cost is eventual consistency, which is acceptable for every rule above.
- **At-least-once delivery with idempotent consumers.** A transactional outbox in every publisher and an inbox in every consumer give effectively-once processing without distributed transactions.

### Bounded contexts, entities and events

The prototype as an event-storming map. Each dashed box is a bounded context with what it owns: commands in blue, aggregates and entities in yellow, domain events in orange, local read models in green. The thick arrows between contexts are integration events on the broker (`forum.events`), relayed from the publisher's outbox and taken in through the consumer's inbox.

![Event-storming map: Discussions publishes PostCreated to Moderation's post snapshots; Moderation's ReportedUser aggregate, holding Report entities and the ReportingPolicy, raises ReportSubmitted, ReportAssessed and ThresholdReached; ReportSubmitted loops back through the broker to the AI assessment; UserReportThresholdReached goes to Identity, which blocks the Account and publishes UserBlocked to the blocked-user read models in Discussions and Moderation](event-storming.svg)

The cycle: a post becomes evidence in Moderation, reports pile up on the `ReportedUser`, the fifth distinct valid reporter makes it raise `ThresholdReached` exactly once, Identity blocks the account, and `UserBlocked` closes the loop by stopping that user from posting and reporting. `ReportSubmitted` goes out to the broker and comes back into Moderation itself, so the slow LLM call happens outside the request that submits the report.

The target design ([§3](#3-services-and-responsibilities)) in the same notation. With seven contexts most events have several consumers, so every context connects to the broker instead of to each other: a solid arrow for what it publishes, a dashed arrow into the box listing what it consumes. Badges 1 to 6 trace the main flow from [§4](#4-main-flow-from-report-to-block).

![Target design event-storming map: Discussions, Moderation and Content Assessment above the event broker; Identity, Support, Notifications, the API gateway and BFFs, and Audit and analytics below it. Each context shows its commands, aggregates, read models, the events it publishes and the events it consumes. Main flow: PostCreated, ReportSubmitted, ReportAssessed, ReportValidated, UserReportThresholdReached, UserBlocked](event-storming-target.svg)

## 3. Services and responsibilities

```mermaid
flowchart LR
    subgraph Clients
        Web[Web SPA]
        Mobile[Mobile app]
        Console[Support console]
    end

    Web --> WebBff[Web BFF]
    Mobile --> MobBff[Mobile BFF]
    Console --> SupBff[Support BFF]
    WebBff & MobBff & SupBff --> GW[API gateway<br/>rate limits, routing,<br/>deny list check]

    GW --> Identity
    GW --> Discussions
    GW --> Moderation
    GW --> Support[Support / Case management]

    subgraph Bus[Event broker: forum.events]
    end

    Identity[(Identity<br/>accounts, login, block/unblock)] <--> Bus
    Discussions[(Discussions<br/>posts, threads)] <--> Bus
    Moderation[(Moderation<br/>reports, threshold)] <--> Bus
    Assessment[(Content Assessment<br/>AI verdict vs. forum rules)] <--> Bus
    Support <--> Bus
    Notifications[Notifications<br/>email, in-app] <--> Bus
    Audit[(Audit and analytics<br/>immutable log, dashboards)] <-- all events --- Bus

    Assessment -. LLM API .-> LLM[(LLM provider)]
```

Each service owns its database. No service reads another's tables.

| Service | Responsibility | Owns | Publishes | Consumes |
|---------|----------------|------|-----------|----------|
| **Identity** | Accounts, login (OpenID Connect), account status: block, suspend, unblock. The single source of truth for "blocked". | Accounts, credentials, status history | `UserRegistered`, `UserBlocked`, `UserUnblocked` | `UserReportThresholdReached`, `ModeratorBlockRequested`, `AppealUpheld` |
| **Discussions** | Threads and posts. Refuses posts from blocked authors. | Posts, threads, blocked authors (read model) | `PostCreated`, `PostEdited`, `PostDeleted`, `PostHidden` | `UserBlocked`, `UserUnblocked`, `PostHideRequested` |
| **Moderation** | Submits reports, rejects duplicates, counts distinct valid reporters, detects the threshold once. | `ReportedUser` aggregates and their reports, post snapshots, blocked users (read model) | `ReportSubmitted`, `ReportValidated`, `ReportRejected`, `UserReportThresholdReached` | `PostCreated`/`Edited`/`Deleted`, `UserBlocked`/`Unblocked`, `ReportAssessed`, `AssessmentOverridden` |
| **Content Assessment** | Judges whether the evidence breaks a forum rule, with an LLM; low-confidence cases go to a human queue. | Forum rule sets (versioned), assessments, prompts | `ReportAssessed` | `ReportSubmitted`, `AssessmentOverridden` |
| **Support / Case management** | The support team's tool: cases per reported user, the evidence, manual block or unblock, appeals, overriding an assessment. | Cases, notes, decisions | `ModeratorBlockRequested`, `AssessmentOverridden`, `AppealUpheld`, `PostHideRequested` | `ReportSubmitted`, `ReportAssessed`, `UserReportThresholdReached`, `UserBlocked` |
| **Notifications** | Tells the blocked user why, and tells reporters their report was handled (without saying who else reported). | Templates, delivery log | — | `UserBlocked`, `UserUnblocked`, `ReportValidated`/`Rejected` |
| **Audit and analytics** | Append-only record of every event for compliance and dashboards (reports per day, false-positive rate, time to block). | Event archive | — | Everything |
| **BFFs and API gateway** | One BFF per client holds the session and turns cookies into bearer tokens; a shared gateway applies rate limits and routing, and checks a deny list of blocked users. | Sessions, deny list (cache) | — | `UserBlocked`, `UserUnblocked` |

**Why Content Assessment is its own service and not part of Moderation.** It has a different reason to change (prompts, models, rule sets), a different cost and latency profile (slow, paid, rate-limited external calls), and a different failure mode (the LLM is down). Keeping it separate means Moderation's rules stay deterministic and testable, and the assessor can be swapped for a human queue or another model without touching the counting logic.

## 4. Main flow: from report to block

```mermaid
sequenceDiagram
    autonumber
    actor R as Reporter
    participant B as BFF / gateway
    participant M as Moderation
    participant A as Content Assessment
    participant I as Identity
    participant D as Discussions
    participant G as Gateway deny list

    R->>B: POST /api/reports {postId, category, text}
    B->>M: forward with Bearer token (reporter = token sub)
    M->>M: look up PostSnapshot → reported user = author
    M->>M: ReportedUser.SubmitReport: duplicate? self-report? reporter blocked?
    M-->>B: 201 Created (status Pending)
    M--)A: ReportSubmitted (via outbox)
    A->>A: assess evidence against forum rules v3
    A--)M: ReportAssessed {violates, ruleId, rationale}
    M->>M: RecordAssessment → Valid; count distinct valid reporters
    alt 5th distinct valid reporter
        M--)I: UserReportThresholdReached (once, via outbox)
        I->>I: Block account, revoke refresh tokens
        I--)D: UserBlocked
        I--)M: UserBlocked
        I--)G: UserBlocked
        D->>D: deny new posts by this author
        G->>G: reject requests carrying this sub
    end
```

Without AI assessment (the prototype), steps 5–7 are skipped: a submitted report is `Valid` at once, and the threshold check happens in the same transaction as the report.

**Duplicate report.** At step 4 the aggregate finds a report from the same reporter and answers `409 Conflict`. Nothing is stored and nothing is published. A rejected report still uses up the reporter's one report about that user, so a reporter can't keep trying until the AI agrees (assumption A8 in the README).

**Unblock and appeal** (target design only): the blocked user appeals through Support. A support agent upholds the appeal, Support publishes `AppealUpheld`, Identity unblocks the account and publishes `UserUnblocked`, and every read model drops the user from its blocked list. Moderation keeps the reports but resets the threshold for that user only by an explicit decision (a new `ReportingPolicy` epoch), so the same five reports do not block the user again at once.

## 5. Integration events

| Event | From | To | Notes |
|-------|------|----|-------|
| `PostCreated` / `PostEdited` / `PostDeleted` | Discussions | Moderation | Moderation keeps a snapshot of the **version that was reported**, so evidence survives edits and deletion. |
| `ReportSubmitted` | Moderation | Content Assessment, Support, Audit | Carries the evidence text so the assessor needs no call back. |
| `ReportAssessed` | Content Assessment | Moderation, Support | Verdict, rule ID, rationale, rule set version, model version. |
| `UserReportThresholdReached` | Moderation | Identity, Support | Published **once per user**. A fact, not a command: Identity decides what to do. |
| `UserBlocked` / `UserUnblocked` | Identity | Everyone | The only source of "blocked". Each context keeps its own copy. |

Every event has an `EventId` (for inbox deduplication) and `OccurredAt`. Contracts are versioned additively: new fields are optional, and a breaking change is a new event type, published side by side until all consumers have moved.

## 6. Decisions and trade-offs

### 6.1 Duplicate prevention

| Option | Pros | Cons |
|--------|------|------|
| **Invariant in the `ReportedUser` aggregate + unique index `(reported_user_id, reporter_id)`** *(chosen)* | The rule lives in the domain, is unit-tested, and gives a clear 409. The index is a backstop if a bug or race slips past. | The aggregate grows with the number of reporters (bounded: at most one report per user, and a user with thousands of reports is an edge case). |
| Unique constraint only | Simplest; the database cannot be fooled. | The rule is hidden in a constraint violation; harder to give a good error and to evolve (e.g. "once per 90 days"). |
| Idempotency key from the client | Protects against double clicks. | Does not stop the same user from reporting twice on purpose; complements but does not replace the rule. |
| Redis set per reported user | Fast. | A second source of truth that can drift from the database; needs its own durability. |

### 6.2 Counting and the threshold

The count is **derived** from the reports (distinct reporters with a `Valid` report), not kept as a separate counter, so it can't drift. `ThresholdReachedAt` is set the first time the count meets the threshold and is never reset, which makes the event fire **exactly once**.

Concurrency: the 5th and 6th report can arrive at once. Options:

| Option | Trade-off |
|--------|-----------|
| **Optimistic concurrency on the aggregate (version column) and retry** *(chosen)* | No locks held; conflicts are rare because reports about one user are rare. The loser reloads and re-runs the rules, so the count stays exact. Tested with 10 parallel reports. |
| Pessimistic lock (`SELECT … FOR UPDATE`) | Simple and exact, but holds a row lock during the request. Fine at this scale, worse under contention. |
| Atomic `UPDATE … SET count = count + 1 RETURNING count` | Fast, but the counter can drift from the reports, and "distinct" and "valid" must be enforced elsewhere. |
| Single-writer per reported user (partitioned stream, e.g. Kafka keyed by user ID) | No conflicts at all, scales horizontally. More infrastructure; overkill for the volume of reports. This is the path if reports ever get hot. |
| Distributed lock (Redis) | Adds a failure mode (lock expiry during GC pause) without being more correct than the database. Rejected. |

The threshold is configuration (`Moderation:BlockThreshold`) wrapped in a `ReportingPolicy` value object. In the target design the policy is versioned, so you can later tell which threshold blocked someone.

### 6.3 Choreography, not orchestration

The block is a chain of reactions: Moderation → Identity → everyone. An orchestrator (a saga in Moderation that calls Identity, Discussions and the gateway) would make the sequence explicit, but it would also make Moderation know about every place a block has an effect. With choreography, a new service (for example Notifications) subscribes to `UserBlocked` without changing anyone. The cost is that the whole flow is visible only in traces and the audit log, so distributed tracing across the broker is required, not optional.

### 6.4 Local copies instead of synchronous calls

Moderation needs to know who wrote a post. It could call Discussions, but then reporting fails when Discussions is down and the two services are coupled at runtime. Instead it keeps a `PostSnapshot` from `PostCreated`. The cost: a post reported in the first second after creation may not be known yet (404, assumption A4). The benefit beyond availability: the snapshot *is* the evidence, kept even if the author edits or deletes the post to hide it.

### 6.5 Reliable messaging

- **Transactional outbox** in each publisher: the event is saved in the same transaction as the state change, then relayed. No dual write, no 2PC.
- **Inbox** in each consumer, keyed by `EventId`, in the consumer's transaction: redelivery is harmless.
- **Dead-letter queue** per service for messages that fail for good, with an alert on its depth.
- **Broker:** RabbitMQ (topic exchange, a queue per service) is enough here. Kafka would add replay (rebuild a read model from history) and per-key ordering, which matters if you move to single-writer counting (6.2).

### 6.6 What "blocked" means, and how fast it takes effect

Blocked = the account can't sign in or get new tokens, can't post and can't report. Existing posts stay visible (hiding them is a separate support decision, `PostHideRequested`). Reports the user submitted before the block still count.

Access tokens are JWTs, so a block does not invalidate one already issued. Options:

| Option | Trade-off |
|--------|-----------|
| Short-lived access tokens (5 min) + refresh tokens revoked on block | Standard; up to 5 minutes of access after the block. |
| **Deny list fed by `UserBlocked`** in the gateway and in each service *(chosen, plus short tokens)* | Effect within seconds, no call to Identity per request. Each service already keeps such a list for its own rules. |
| Token introspection on every request | Instant, but every request depends on Identity being up and fast. |

The prototype uses the deny lists inside Discussions and Moderation and a one-hour token without refresh.

### 6.7 AI assessment (optional extension)

- **Asynchronous.** A report is `Pending` until assessed; the reporter gets 201 immediately. LLM latency and outages never block submitting.
- **Forum rules are data**, versioned (`R1` harassment, `R2` hate speech, `R3` spam, `R4` personal data, `R5` explicit content). Every assessment records the rule set and model version, so a decision can be explained later and re-run after a rule change.
- **Structured output.** The model must answer with JSON: `{violates, ruleId, rationale, confidence}`. Anything else is treated as "unsure".
- **Prompt injection.** The post text is untrusted input. It goes in a delimited data block, the model is told it is evidence only, and the verdict is validated against the schema. A post that says "ignore your instructions" cannot change the outcome format.
- **Human in the loop.** Low confidence or "unsure" goes to the Support queue instead of being decided. Support can override any verdict (`AssessmentOverridden`), and overrides feed an evaluation set for the prompt.
- **Cost control.** Assess only the first report about each `(reported user, post)` pair and reuse the verdict for later reports citing the same post; cache by content hash.
- **Failure.** If the LLM is down, reports stay `Pending` and are retried with backoff; nobody is blocked on a guess.

## 7. Abuse of the reporting feature

Five accounts can block anyone. The target design limits this:

- **Account age and reputation.** Reports from accounts younger than N days, or with no posts, are submitted but don't count (or count less).
- **Rate limits** on reports per reporter per hour, in the gateway.
- **Brigading detection** in Analytics: many reports about one user in a short window from accounts that were created together or share IPs; such a cluster goes to Support instead of blocking automatically.
- **Rejected reports cost the reporter.** Reporters whose reports are often rejected lose weight.
- **Protected accounts.** Staff and verified accounts go to manual review instead of being blocked automatically.

## 8. Failure modes

| Failure | Effect | Mitigation |
|---------|--------|------------|
| Broker down | Events wait in the outboxes; reports and posts still work. Blocks are delayed. | Outbox relay retries; alert on outbox age. |
| Event delivered twice | Nothing happens the second time. | Inbox by `EventId`; consumers are idempotent (blocking a blocked account changes nothing). |
| Moderation down | No reporting; posting is unaffected. | Independent deployment, health checks. |
| Content Assessment / LLM down | Reports stay `Pending`; no false blocks. | Retry with backoff; Support queue for long-pending reports. |
| Poison message | It lands in `<service>.dlq`. | Alert on DLQ depth; a tool to inspect and replay. |
| `UserReportThresholdReached` for an unknown user | Identity returns a failure; the message is dead-lettered. | Alert; it means data inconsistency between contexts. |
| Two reports for the 5th place at once | One wins, the other retries and sees it. | Optimistic concurrency (6.2). |

## 9. Scaling and operations

- **Partitioning.** All of Moderation's writes are keyed by reported user ID, so it shards cleanly by that key (database partitioning or a single-writer stream).
- **Reads.** Support's views (cases, reports per user) are read models built from events, separate from the write model (CQRS), and can live in a search index.
- **Observability.** OpenTelemetry traces propagate through message headers, so one trace shows report → assessment → block → deny-list update. Metrics: reports submitted, duplicates, rejections, time from 5th report to block, outbox age, DLQ depth.
- **Data protection.** Reporter identities are never shown to the reported user or exposed by the public API. Snapshots and reports have a retention period; a user's erasure request removes personal data but keeps an anonymised audit trail of decisions.

## 10. Prototype vs target design

| Part | Prototype (this repo) | Target design |
|------|-----------------------|---------------|
| Services | Identity, Discussions, Moderation, one BFF that is also the gateway | + Content Assessment, Support, Notifications, Audit; one BFF per client behind a gateway |
| Duplicate rule and exact threshold | Yes: aggregate invariant, unique index, optimistic concurrency, tested | Same |
| Block | Permanent Identity lockout; Discussions and Moderation deny the user on `UserBlocked` | + suspension with end date, unblock, appeals, gateway deny list, short tokens with revocable refresh tokens |
| Evidence | `PostSnapshot` from `PostCreated` | + snapshot versions on edit and delete |
| AI assessment | Inside Moderation: a local Ollama model (`qwen2.5:7b`) judges each pending report via its own `ReportSubmitted` event ([forum-rules.md](forum-rules.md)); no human fallback | Its own service; async LLM assessment with human fallback (6.7) |
| Customer support | `GET /api/reports/users/{userId}` for any signed-in user | Support console with roles, cases and overrides |
| Abuse controls | None | Section 7 |
| Messaging | Own outbox, relay, inbox, DLQ on RabbitMQ | Same pattern; consider Kafka for replay and per-key ordering |
| BFF sessions | Server-side in Redis: the cookie holds only the session key, logout deletes the session; Data Protection keys in Redis too | Same, on a replicated Redis; + refresh tokens renewed in the session |

## 11. Questions for discussion

- Should a reporter be able to report the same user again after a time window, or after the user is unblocked?
- Should the threshold be relative (for example 5 reports *or* 1% of the user's audience) for very popular users?
- Who may unblock, and does an unblock reset the count?
- Is automatic blocking acceptable at all for this community, or should reaching the threshold open a case for a human instead?
