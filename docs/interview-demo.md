# Interview demo script

A running order for the 90-minute interview, and the commands for the live demo. Demo 2 was run as written on 2026-12-10 and its output is real. Demo 1 uses the same driver commands as the block demo in the run-forum skill, but has not yet been run end to end with AI assessment on: rehearse it once before the interview.

## Running order

| Minutes | Part | Show |
|---|---|---|
| 0–20 | System design | [system-design.md](system-design.md): the problem, the services and their events, the main flows, the trade-offs. The [event-storming maps](event-storming-target.svg) if the discussion goes into the domain. |
| 20–35 | Live demo | The commands below: a block after five reports, then one accepted and one rejected AI assessment. |
| 35–55 | Code | `ReportedUser.SubmitReport` (duplicates, threshold once), the optimistic-concurrency retry in `SubmitReportHandler`, the outbox and inbox, `ReportSubmittedConsumer` and `LanguageModelReportAssessor`. The tests that pin each rule (README, "Tests"). |
| 55–70 | AI-agent workflow | [ai-workflow.md](ai-workflow.md): setup, plans as instructions, what was accepted, changed and rejected, mistakes. |
| 70–90 | Questions | |

## Before the interview

1. Start Docker. On a machine without an NVIDIA GPU, `export Ollama__Gpu=false` in the shell that runs `up` (see [forum-rules.md](forum-rules.md#running-it)); assessments then take tens of seconds instead of a few.
2. Start from clean data, so no demo user is blocked from an earlier run. Remove the PostgreSQL and RabbitMQ volumes, and keep the Ollama one (it holds the 4.7 GB model):

   ```bash
   D=.claude/skills/run-forum/driver.mjs
   node $D down
   docker volume ls -q | grep -E 'forum\.apphost-.*-(postgres|messaging)-data' | xargs -r docker volume rm
   ```

3. Start the system and warm up the model. The first assessment loads the model, which takes about a minute; do it now, not on screen:

   ```bash
   node $D up
   id=$(node $D create "Warm-up post" bob@forum.test | grep -oE '[0-9a-f-]{36}')
   node $D report $id alice@forum.test Spam "Warm-up"
   ```

   After a minute, `node $D reported bob@forum.test` shows the report as `Rejected` with a rationale. Later assessments take a few seconds.

4. Open http://localhost:4200 and sign in as alice (`alice@forum.test` / `forum-demo`), to show the UI side of reporting: the ⋯ menu on a post, the report dialog, the "Report sent" toast.

## Demo 1: block after five distinct reporters

```bash
id=$(node $D create "Frank here: you are all idiots and morons." frank@forum.test | grep -oE '[0-9a-f-]{36}')
for u in alice bob carol dave erin; do node $D report $id $u@forum.test Harassment "Insults everyone"; done
node $D report $id alice@forum.test        # 409: alice already reported frank
```

Each report answers `201` and starts as `Pending`. Within seconds the model marks each one `Valid` (rule R1). After the fifth, `node $D reported frank@forum.test` shows `validReporterCount: 5` and a `thresholdReachedAt`. Identity then locks the account:

```bash
node $D token frank@forum.test             # fails: the account is locked
```

Points to make: the duplicate does not change the count; the threshold event is raised once (the outbox has one `UserReportThresholdReached`); `UserBlocked` reaches Discussions and Moderation, so frank can neither post nor report.

## Demo 2: one accepted and one rejected report

```bash
bad=$(node $D create "Dave here: Erin, you are a pathetic idiot." dave@forum.test | grep -oE '[0-9a-f-]{36}')
ok=$(node $D create "Dave here: the new park on Elm Street has great running trails." dave@forum.test | grep -oE '[0-9a-f-]{36}')
node $D report $bad carol@forum.test Harassment "Insults people by name"
node $D report $ok alice@forum.test Spam "Looks like an advert"
node $D reported dave@forum.test
```

Real output from a run on 2026-12-10, after about 20 seconds:

| Post | Status | Assessment |
|---|---|---|
| The insult | `Valid` | `R1`: "The post contains personal attacks and insults directed at specific individuals by name." |
| The park | `Rejected` | "The post is a personal recommendation and does not promote a product, service, or link unsolicited." |

Points to make: the verdict is about the post, not the reporter's category (the "Spam" report was judged against every rule); a rejected report still uses up alice's one report about dave; only `Valid` reports count toward the five.

## If something goes wrong

| Symptom | What to do |
|---|---|
| A report stays `Pending` | The model is still loading, or Ollama is down. Check the `ollama` resource in the Aspire dashboard. The message is retried, then dead-lettered; nothing is blocked on a guess. |
| `up` refuses: "Already answering" | Another AppHost holds the ports. Stop it, then run `up` again. |
| A demo user is already blocked | The data volume kept an old block. Redo step 2 of "Before the interview". |
