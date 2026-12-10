# Rename "file report" to "submit report"

## Context
"File a report" isn't clear to the user. The verb becomes "submit": the action is `SubmitReport` and its event is `ReportSubmitted`. The user chose to rename both. Behaviour does not change. The work goes on the open branch `feat/ai-moderation` (PR #22) as a separate `refactor(moderation)` commit.

## Renames
| Old | New |
|---|---|
| `ReportedUser.FileReport(...)` | `ReportedUser.SubmitReport(...)` |
| `Features/FileReport/` folder; `FileReportCommand`, `FileReportHandler`, `FileReportEndpoint` (and the endpoint's `.WithName("FileReport")` and request/response records) | `Features/SubmitReport/`; `SubmitReportCommand`, `SubmitReportHandler`, `SubmitReportEndpoint`, `SubmitReportRequest`/`SubmitReportResponse` |
| Domain event `Domain/Reports/ReportFiled.cs` | `ReportSubmitted.cs` |
| Contract `src/common/Forum.Contracts/Moderation/ReportFiled.cs` | `ReportSubmitted.cs` |
| `Features/AssessReport/ReportFiledConsumer.cs` | `ReportSubmittedConsumer.cs` |
| `using ReportFiled = ...` / `DomainReportFiled` aliases | `ReportSubmitted` / `DomainReportSubmitted` |
| Tests: `FileReportHandlerTests.cs`, `ReportFiledConsumerTests.cs`, plus test method names that contain `FileReport`/`ReportFiled` | `SubmitReportHandlerTests.cs`, `ReportSubmittedConsumerTests.cs`, … |
| Angular `reports.api.ts`: `FileReportRequest`/`Response`, `file(...)`; caller `report-dialog.ts:173` | `SubmitReportRequest`/`Response`, `submit(...)` |

Files are renamed with `git mv` so their history is kept. Identifiers are changed in every file that the `FileReport|ReportFiled|fileReport` grep finds (26 files, 173 hits) under `src/`, `tests/`, `docs/`, `README.md` and `src/common/Forum.BuildingBlocks.Domain/README.md`.

## Generated files and side effects
- **openapi.json:** rebuild `src/Forum.Moderation.Api` to regenerate it. The operationId and schema names change. `OpenApiTests.cs` asserts names, so update it to match.
- **Routing key:** it is the contract's type name (`Topology.RoutingKeyFor` → `eventType.Name`), so it becomes `ReportSubmitted`. Topology is declared at startup, so nothing else changes. Old outbox rows in a local dev volume that use `ReportFiled` will be unroutable and stay in the outbox. Only dev data is affected, and it is harmless.
- **No migration:** event type names aren't stored in the Moderation tables. The outbox stores the type name, which only affects the dev rows above.
- **Docs:** update the identifiers and the matching prose ("ReportFiled" → "ReportSubmitted") in `docs/system-design.md`, `docs/glossary.md`, `docs/forum-rules.md`, the README, and the text labels in `docs/event-storming*.svg`.
- **Left alone:**
  - Plan files in `plans/`, which are historical.
  - The `.claude/worktrees/sql-tracing` copy.
- **Postman collection:** request names say "report", not "file", so the rename doesn't touch it. Recheck with the grep.

## Verification
1. `dotnet build Forum.slnx`: passes with warnings as errors, and `openapi.json` is regenerated.
2. `dotnet test Forum.slnx`: all 225 tests pass.
3. `npm test` in `forum-client`: all 73 tests pass, and `ng build` passes.
4. `dotnet csharpier check .`
5. The grep `FileReport|ReportFiled|fileReport` outside `plans/` and `.claude/` returns nothing.
6. Optional: live check with run-forum. Restart the AppHost, then `report` a post. The status goes Pending → Valid or Rejected, and `moderation.dlq` = 0.
7. Commit `refactor(moderation): rename file report to submit report` and push to PR #22.
