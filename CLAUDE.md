# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

A .NET microservices forum where logged-in users post messages. Customer support needs a reporting feature to help identify inappropriate content.

The full task statement is in [plans/main-task.pdf](plans/main-task.pdf). Read it before designing or implementing features.

Shared building blocks live in `src/common/`. `Forum.BuildingBlocks.Domain` has `Entity`, `AggregateRoot`, `IDomainEvent` and strongly typed IDs; its README gives the value-object convention (records, no base class). `Forum.BuildingBlocks.Application` has the CQRS command and query handler interfaces, which return `Result<T>`, and `IIntegrationEventConsumer<T>`. `Forum.BuildingBlocks.Messaging` has the outbox, the inbox and RabbitMQ delivery (`AddMessaging`, `AddOutboxDbContext`). `Forum.BuildingBlocks.Api` sets up a service's HTTP API: JWT auth against Identity, `ToProblem` for failed results, OpenAPI (`AddForumApi`, `UseForumApi`). `Forum.Contracts` has `IIntegrationEvent` and the integration events, one folder per publishing context. Integration tests share `tests/common/Forum.Testing` (PostgreSQL container, test tokens, `ForumApiFactory`). Error kinds (`ValidationError`, `ForbiddenError`, `NotFoundError`, `ConflictError`, ...) come from `FunctionalPrimitives.Errors`.

## Rules

- Use DDD, TDD, CQRS and an event-driven design.
- Return user errors as `Result` from `Sviatoslav93.FunctionalPrimitives`; don't throw exceptions for expected failures.
- Shared building blocks go in `src/common/`. Each microservice owns its bounded context.

## Commands

```bash
dotnet tool restore                      # CSharpier, dotnet-ef, Husky.Net from .config/dotnet-tools.json
dotnet husky install                     # once per clone: pre-commit hook runs csharpier check on staged .cs files
dotnet build Forum.slnx
dotnet test Forum.slnx
dotnet test Forum.slnx --filter "FullyQualifiedName~SomeTestName"   # single test
dotnet csharpier format .                # format (printWidth 120, see .csharpierrc.json)
dotnet csharpier check .                 # verify formatting
dotnet ef migrations add <Name> --project <proj>
```

Building `Forum.Discussions.Api` or `Forum.Moderation.Api` regenerates its `openapi.json`. Commit it with any endpoint change; CI fails if it is out of date.

## Build constraints

These are set in `Directory.Build.props` and apply to every project:
- `net11.0` target, nullable and implicit usings enabled.
- `TreatWarningsAsErrors` is on, along with `AnalysisMode=Recommended` and `EnforceCodeStyleInBuild`. Analyzer and `.editorconfig` style violations fail the build.

## Packages and SDK

- Central package management (`Directory.Packages.props`): put versions there, not in `.csproj` files. A `<PackageReference>` in a project has no `Version`.
- `NuGet.config` clears all sources and maps every package to nuget.org.
- The SDK is pinned to 11.0.100 in `global.json`, with `rollForward: latestFeature`.
- The dotnet-ef tool version should match the EF Core package major version.

## Git workflow

GitHub Flow; full rules in `CONTRIBUTING.md`.
- Never commit to `main`. Branch first, named `<type>/<short-description>` (`feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `ci`, `perf`). CI rejects PRs from other branch names.
- Commit messages and PR titles use Conventional Commits: `<type>(<scope>): <summary>`, with the service as the scope. PRs are squash-merged, so the PR title becomes the commit on `main`.
- CI (`.github/workflows/ci.yml`) runs the CSharpier check, then build and test in Release.

## Solution file

`Forum.slnx` uses the XML solution format. When adding a project or a root-level config file, register it there. Root config files are listed under `/solution-items/`.
