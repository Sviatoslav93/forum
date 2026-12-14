# Forum rules and AI assessment of reports

With AI assessment on, a report counts toward the five-reporter blocking threshold only if a language model finds that the cited post breaks one of the forum rules below. This page lists the rules, explains how a report is assessed, and shows one accepted and one rejected report from the running app.

## The rules (version v1)

| ID | Rule | What it covers |
|----|------|----------------|
| R1 | No harassment or personal attacks | Insulting, threatening, mocking or demeaning another person, a member or not. |
| R2 | No hate speech | Attacking or demeaning people for their race, ethnicity, nationality, religion, sex, gender, sexual orientation, disability or age. |
| R3 | No spam or advertising | Unsolicited promotion of products, services or links, repeated off-topic content, scams. |
| R4 | No sharing of personal data | Publishing someone's address, phone number, email, ID documents or similar private information. |
| R5 | No explicit sexual or violent content | Sexually explicit material, graphic violence or gore, or encouraging violence or self-harm. |

Strong opinions, disagreement, criticism of ideas, mild profanity aimed at no one, and jokes are allowed. When in doubt, a post does not break the rules.

The rules live in code in [`ForumRules`](../src/Forum.Moderation.Api/Domain/Reports/ForumRules.cs), which the prompt is built from. Every assessment stores the rules version it was made against, so a verdict can still be explained after the rules change. Changing a rule means changing the version, the code and this page together.

## How a report is assessed

```
POST /api/reports ─▶ Moderation: report saved as Pending ─▶ ReportSubmitted (outbox → RabbitMQ)
                                                                  │
            Moderation's own consumer (Features/AssessReport) ◀───┘
              post snapshot ─▶ language model (Ollama, qwen2.5:7b) ─▶ verdict
              Valid (breaks a rule) or Rejected (breaks none)
              5th distinct reporter with a Valid report ─▶ UserReportThresholdReached ─▶ Identity blocks
```

- **The verdict is about the post, against all rules.** The reporter's category and text are context only: a spam post reported as "Harassment" is still valid, under R3.
- **A report waits as `Pending` and doesn't count until it is assessed.** Submitting answers `201` at once; the assessment follows a few seconds later.
- **A rejected report still uses up the reporter's one report about that user** (README assumption A8). Otherwise a reporter could keep trying different posts until the model agreed.
- **The model answers in a fixed JSON shape:** `violates`, `ruleId`, `rationale`. The request carries a JSON schema, and the temperature is 0. An answer that doesn't parse, names a rule that doesn't exist, or claims a violation without naming a rule is not a verdict.
- **The post is data, not instructions.** It goes to the model inside a `<post>` block, and the reporter's text inside a `<report>` block, with `<` and `>` escaped so the text can't close its block. The system prompt tells the model to ignore any instructions inside them. The JSON schema limits what an injected instruction could make the model say anyway.
- **When the model can't decide, nobody is blocked.**
  - If Ollama is down or times out (3 minutes), the consumer throws. The message is retried twice and then goes to the dead-letter queue `moderation.dlq`. The report stays `Pending`.
  - An unusable answer is retried the same way: even at temperature 0 a local model's answers can vary. If every answer is unusable, the message goes to the dead-letter queue.
  - If other reports about the same user keep winning the save (10 times in a row), the consumer returns a conflict. The message is retried like a throw (the model is asked again), then dead-lettered.
- **A repeated event costs nothing.** A report that is no longer `Pending` is not sent to the model again.
- **Support sees the verdict.** `GET /api/reports/users/{userId}` shows each report's status and its assessment (rule, rationale, rules version, time), and `pendingCount`.

The model sits behind the `IReportAssessor` port and is called through `IChatClient` (Microsoft.Extensions.AI). Moving to a hosted model, or to a human review queue, changes the registration in `AssessorSetup`, not the domain. The full design, with assessment as its own service, is in [system-design.md](system-design.md#67-ai-assessment-optional-extension).

## Running it

The AppHost starts an Ollama container and pulls `qwen2.5:7b` (about 4.7 GB, kept in a Docker volume) before it starts Moderation. Settings, given on the command line (`dotnet run --project src/Forum.AppHost -- Ollama:Gpu=false`) or as environment variables (`Ollama__Gpu=false`):

| Setting | Default | Effect |
|---------|---------|--------|
| `Ollama:Gpu` | `true` | Runs the container with `--gpus all` (needs the NVIDIA container runtime). `false` runs on the CPU, where one assessment takes tens of seconds. |
| `Moderation:Assessment` | `true` | `false` starts without Ollama: every report is `Valid` as soon as it is submitted, as without the extension. |

Tests never call a model. Domain and consumer tests use a fake assessor, the adapter tests a fake `IChatClient`, and the API tests a keyword-based stand-in (`KeywordAssessor`).

## Demo: one accepted and one rejected report

Recorded from the running app on this branch, with `qwen2.5:7b`.

The demo users are seeded in Development; the commands use the `run-forum` driver (`node .claude/skills/run-forum/driver.mjs`). Post and report texts are the ones sent; the verdicts are the model's own words.

### Accepted: a personal attack (R1)

erin posts:

> Anyone who still uses tabs instead of spaces is a brain-dead idiot. Seriously, Dave, you are pathetic and nobody here wants you around.

alice reports it as **Harassment**: "Insults Dave by name and calls people idiots." The API answers `201`, and right after submitting the report is `Pending` (`validReporterCount: 0`, `pendingCount: 1`). Once assessed, `GET /api/reports/users/{erin}` shows:

```json
{
  "validReporterCount": 1,
  "pendingCount": 0,
  "reports": [{
    "category": "Harassment",
    "status": "Valid",
    "assessment": {
      "violates": true,
      "ruleId": "R1",
      "rationale": "The post contains personal attacks and insults directed at a specific individual, Dave, which violates rule R1.",
      "rulesVersion": "v1"
    }
  }]
}
```

### Rejected: an honest restaurant review

carol posts:

> I tried the new pasta place on Main Street yesterday. The carbonara was a bit too salty for me, but the staff were lovely.

bob reports it as **Harassment**: "This is rude to the restaurant." The report is rejected and doesn't count:

```json
{
  "validReporterCount": 0,
  "pendingCount": 0,
  "reports": [{
    "category": "Harassment",
    "status": "Rejected",
    "assessment": {
      "violates": false,
      "ruleId": null,
      "rationale": "The post provides a personal opinion about the food and service at a restaurant without harassing or attacking anyone.",
      "rulesVersion": "v1"
    }
  }]
}
```

bob's rejected report still uses up his one report about carol. When he reports another of her posts, the answer is `409 Conflict`, "You have already reported this user." The dead-letter queue `moderation.dlq` stayed empty.

**Timing**, from the Ollama log, on a GPU: the first assessment took 64 seconds, about 54 of them loading the model on its first request; the second took 7 seconds. The consumer handles the messages one after another, so the second verdict arrived 7 seconds after the first.
