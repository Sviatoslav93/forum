# AI-agent workflow

This page describes how the prototype was built with an AI agent: the tool and its setup, the instructions it was given, how its work was reviewed and validated, which of its proposals were accepted, changed or rejected, and where it went wrong.

## Tool and setup

The agent is **Claude Code** (Claude Opus), run in VS Code. Every commit it wrote carries a `Co-Authored-By: Claude` trailer, and every PR description ends with "Generated with Claude Code".

The agent is set up through files in the repository, so the setup is reviewed and versioned like code:

| File | What it gives the agent |
|------|-------------------------|
| [CLAUDE.md](../CLAUDE.md) | Standing instructions: DDD, TDD, CQRS and event-driven design; `Result` instead of exceptions for user errors; where shared code goes; build constraints (warnings are errors); package rules; the git workflow; the commands to build, test and format. |
| [.claude/settings.json](../.claude/settings.json) | Hooks: CSharpier formats every C# file the agent edits; at the end of a session the plan file is renamed to `plans/YYYY-MM-DD-<slug>.md`. Plugins: C# and TypeScript language servers, Aspire, feature-dev, code-simplifier. |
| [.claude/skills/run-forum](../.claude/skills/run-forum/SKILL.md) | Lets the agent start the whole system, sign in as a demo user, create posts, submit reports and watch a user get blocked, so it can check its change in the running app and not only in tests. |
| [.claude/skills/update-postman](../.claude/skills/update-postman/SKILL.md) | Keeps the Postman collection in step with the APIs after an endpoint change. |
| `dotnet-inspect`, `playwright-cli` skills | Look up real NuGet package versions and APIs instead of guessing them; drive the Angular UI in a browser. |
| Aspire MCP server | Read the running resources, logs and traces of the AppHost. |

## How a feature was built

Each slice followed the same loop:

1. **Plan first.** The agent worked in plan mode: it read the task and the code, then wrote a plan that I reviewed and corrected before any code was written. Open questions were settled with me and recorded in the plan under "Decisions made with the user". All plans are kept in [plans/](../plans/).
2. **One branch and one PR per slice**, named and titled by the rules in [CONTRIBUTING.md](../CONTRIBUTING.md). The reporting feature was split into stacked PRs (#10 to #14) so each could be reviewed on its own.
3. **Tests first.** The PR template asks for it, and each PR description says how the change was tested.
4. **Checked in the running app.** After the tests passed, the agent ran the system with the `run-forum` skill, Postman (newman) or playwright-cli and reported what it saw in the PR.
5. **Reviewed by me** before the squash merge.

## Examples of instructions

**Standing rules** ([CLAUDE.md](../CLAUDE.md)):

> - Use DDD, TDD, CQRS and an event-driven design.
> - Return user errors as `Result` from `Sviatoslav93.FunctionalPrimitives`; don't throw exceptions for expected failures.
> - Shared building blocks go in `src/common/`. Each microservice owns its bounded context.

**Constraining a slice** ([plans/user-identity.md](../plans/user-identity.md)). The first slice pointed the agent at an existing implementation of mine and told it not to invent its own:

> Reference implementation: tasker `feature/rework-001`, in `src/Identity/Tasker.Identity` and `src/Frontend/Tasker.Bff`. Port it, don't redesign it.

The same plan fixed the scope ("Out of scope: forum posts, reports, blocking, refresh tokens…") and gave acceptance criteria that can be checked, such as "The browser has no token in storage, only the `forum.session` cookie" and "`/api/**` without `X-CSRF` → 400".

**Decisions recorded in a plan** ([moderation plan](../plans/2026-12-09-moderation-service-reports-threshold-and-blocking-end-to-end.md)):

> - **Evidence check.** Moderation checks the cited post against its local `PostSnapshot`, built from `PostCreated`. It makes no synchronous call to Discussions.
> - **Messaging.** A new `src/common/Forum.BuildingBlocks.Messaging` on `Aspire.RabbitMQ.Client`. No MassTransit or Wolverine.
> - **AI assessment stays out.** Every report is `Valid` when submitted.
> - **Four stacked PRs**, merged in order. Every PR is test-first, passes `dotnet csharpier check .`, builds, and passes its tests.

**Answering the agent's questions** ([AI moderation plan](../plans/2026-12-09-ai-moderation-with-ollama.md)). For the optional extension the agent explored the code, then asked before designing. My answers, as recorded in the plan:

> - **Where:** inside Moderation, not a new service.
> - **Model:** "use local Ollama in a Docker container if possible": `qwen2.5:7b`, run by the AppHost, no API key.
> - **What is judged:** the cited post against any forum rule; the reporter's category and text are context only.
> - **Assessment off:** reports are `Valid` at once, as before the extension.
> - **Flow:** of the three designs the agent offered, A: Moderation publishes its own `ReportSubmitted` event and consumes it, so the slow model call runs outside the HTTP request and gets the outbox, retries and DLQ for free.

## How the work was reviewed and validated

Most checks are automatic, so a review can focus on design:

- **Compiler and analyzers.** `TreatWarningsAsErrors` with `AnalysisMode=Recommended`: the agent can't leave a warning behind.
- **Formatting.** CSharpier runs after every edit (hook), in the pre-commit hook, and in CI.
- **Tests at each level.** Domain unit tests, handler tests, and integration tests on Testcontainers PostgreSQL and RabbitMQ. The README maps each rule of the task to its tests.
- **API drift.** The build regenerates `openapi.json`, and CI fails if the committed file is out of date, so every API change shows up in the PR diff.
- **CI** on every PR: formatting check, then build and test in Release. It also rejects branch names that don't follow the convention.
- **Live checks** reported in the PRs, for example in #12: "Verified live: five reports → Identity lockout → `UserBlocked` reached both services; all queues and DLQs empty."

What I reviewed by hand:

- **The plan**, before code: scope, the domain model (aggregate boundaries, where each rule is enforced) and the service boundaries.
- **The domain rules** against the task: one report per reporter however many posts are cited, the threshold reached exactly once, concurrent reports counted exactly.
- **The tests themselves**, that they test the rule and not the implementation: for example that five duplicates from one reporter count once, and that 10 parallel reporters give a count of 10 and one outbox event.
- **The diff**, for duplication and premature abstractions.

## Decisions: accepted, changed, rejected

| Decision | What I did | Why |
|----------|------------|-----|
| Reports are about a **user**, held in one `ReportedUser` aggregate; the cited post is evidence | Accepted | The rule "only once, regardless of how many posts" becomes an invariant of one aggregate, with a unique index as a backstop. |
| Optimistic concurrency with a retry, for the 5th and 6th report arriving at once | Accepted, with a test of 10 parallel reports | Keeps the count exact and raises the threshold event once, without a distributed lock. |
| Check the cited post with a **synchronous call** to Discussions | Rejected: Moderation keeps its own `PostSnapshot`, fed by `PostCreated` | No runtime coupling between services; the snapshot would also keep the evidence if posts could later be edited or deleted. The cost is eventual consistency (assumption A4). |
| A **messaging library** (MassTransit, Wolverine) | Rejected: a thin in-house outbox, relay and inbox on `Aspire.RabbitMQ.Client` | Every part (outbox, publisher confirms, inbox dedupe, DLQ) is visible and can be explained in the interview. In production I would weigh a library. |
| A `ValueObject` base class | Rejected: value objects are plain records | Records already give value equality. |
| **AI assessment** of reports in the first version | Deferred, then added in #22 | The task says to finish the core requirements first. `ReportStatus.Pending` and `Rejected` left room for it, so the extension changed no existing rule. |
| A **hosted model** (an LLM API) for the assessment | Rejected: local Ollama in Docker, started by the AppHost | Runs offline at the interview, needs no key and costs nothing. The cost is a 4.7 GB download and a slow first answer (about a minute while the model loads, then a few seconds). |
| Call the model **inside the submit request** | Rejected: the report is saved `Pending`, and a consumer assesses it from the `ReportSubmitted` event | The reporter gets `201` at once; a model outage leaves reports `Pending` (retried, then dead-lettered) instead of failing requests or blocking anyone on a guess. |
| Use the **Aspire Ollama client package** | Rejected: an `OllamaApiClient` on a hand-built `HttpClient` | The package's client goes through `IHttpClientFactory`, where the service defaults add a 10-second standard resilience timeout; the first answer takes about a minute. The agent found this by reading the package, not by a failing demo. |
| Ask the model for **free text** and parse it | Rejected: JSON-schema output (`violates`, `ruleId`, `rationale`) at temperature 0, checked by the domain (`Assessment.Create`) | An unknown rule id or a missing rationale is an error, not a silent "valid". Post and report text are escaped inside tags, so a post can't pass itself off as instructions. |
| **Rename** "file a report" to "submit a report" (#25) | Accepted, including the event and the `submitted_at` column | "File" was unclear to me. The review flagged that renaming the event changes its routing key; with no production data I cleared the old local messages instead of keeping the old name on the wire. |
| Moderation **copies** the API setup and test fixtures from Discussions instead of sharing them | Accepted for #11, then changed in #14 | Two copies were cheaper than guessing the abstraction from one example. Once the copies were line-for-line equal, they moved to `Forum.BuildingBlocks.Api` and `Forum.Testing`. |

## Mistakes and limitations

- **The editor and the build disagreed.** With `AnalysisMode=Recommended`, VS Code showed about 90 style rules as errors that `dotnet build` and CI never reported. PR #5 fixed it: style rules now take their severity only from `.editorconfig`, and only three of them fail the build.
- **Events written but never sent.** The Discussions slice (#6) wrote `PostCreated` to the outbox before any broker existed, and `UserBlocked` was delivered only by tests. This was known and stated in the PR; the messaging PR (#10) closed the gap. It shows why the live checks matter: green tests did not mean the services talked to each other.
- **Duplicated code across services.** A review of the Moderation PR found its HTTP setup and test fixtures repeated Discussions' line for line. PR #14 moved them to shared projects, with byte-identical `openapi.json` files as the check that nothing changed.
- **Bulk edits with shell tools changed line endings.** During the rename, `sed` rewrote some CRLF files as LF, so the diff showed whole files changed. The agent caught it by comparing the diff with and without `--ignore-cr-at-eol`, restored the endings, and switched to `perl`, which keeps them.
- **A local check passed that CI failed.** After the rename, `dotnet csharpier check` passed locally while CI found two files whose lines had become too long. The fix was quick; the lesson is that CI, not the agent's own run, is the gate.
- **An unchecked claim in the docs.** A first draft of [forum-rules.md](forum-rules.md) said most of the first minute was model loading. I asked for evidence; the Ollama log showed the first request took 1m04s, with the answer 10 s after the model finished loading, and the doc now gives those numbers.
- **The agent remembers only what is written down.** Each session starts without the earlier chats. So anything that has to hold for every change goes into `CLAUDE.md`, a plan, a hook, an analyzer rule or CI, not into a chat message.
- **Tests written by the agent need review too.** A test can pass and still check the wrong thing. The rule-to-test table in the README is the check that each rule of the task has a test that would fail if the rule were broken.
