# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

A .NET microservices forum where logged-in users post messages. Customer support needs a reporting feature to help identify inappropriate content.

The full task statement is in [plans/main-task.pdf](plans/main-task.pdf). Read it before designing or implementing features.

## Layout

Projects sit directly under `src/` and `tests/`, with no per-service folder. A new service goes in `src/Forum.<Service>.Api/`, and its tests go in `tests/Forum.<Service>.Api.Tests/` and `tests/Forum.<Service>.Api.IntegrationTests/`. Only `Frontend/` groups projects, because the BFF and the Angular client ship together.

Shared building blocks live in `src/common/`. `Forum.BuildingBlocks.Domain` has `Entity`, `AggregateRoot`, `IDomainEvent` and strongly typed IDs; its README gives the value-object convention (records, no base class). `Forum.BuildingBlocks.Application` has the CQRS command and query handler interfaces, which return `Result<T>`, and `IIntegrationEventConsumer<T>`. `Forum.BuildingBlocks.Messaging` has the outbox, the inbox and RabbitMQ delivery (`AddMessaging`, `AddOutboxDbContext`). `Forum.BuildingBlocks.Api` sets up a service's HTTP API: JWT auth against Identity, `ToProblem` for failed results, OpenAPI (`AddForumApi`, `UseForumApi`). `Forum.Contracts` has `IIntegrationEvent` and the integration events, one folder per publishing context. Integration tests share `tests/common/Forum.Testing` (PostgreSQL container, test tokens, `ForumApiFactory`). Error kinds (`ValidationError`, `ForbiddenError`, `NotFoundError`, `ConflictError`, ...) come from `FunctionalPrimitives.Errors`.

## Rules

- Use DDD, TDD, CQRS and an event-driven design.
- Return user errors as `Result` from `Sviatoslav93.FunctionalPrimitives`; don't throw exceptions for expected failures.
- Shared building blocks go in `src/common/`. Each microservice owns its bounded context.

## Commands

```bash
dotnet tool restore                      # CSharpier, dotnet-ef, Husky.Net from .config/dotnet-tools.json
dotnet husky install                     # once per clone: pre-commit hook checks staged .cs (CSharpier) and client files (Prettier)
```

Building `Forum.Discussions.Api` or `Forum.Moderation.Api` regenerates its `openapi.json`. Commit it with any endpoint change; CI fails if it is out of date.

## Packages and SDK

- Central package management (`Directory.Packages.props`): put versions there, not in `.csproj` files. A `<PackageReference>` in a project has no `Version`.
- The dotnet-ef tool version should match the EF Core package major version.

## Git workflow

Git Flow; full rules in `CONTRIBUTING.md`.
- `develop` is the default and integration branch; `main` holds only released, tagged code. Never commit to `main` or `develop` directly.
- Work branches come off `develop` and PR back into it, named `<type>/<short-description>` (`feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `ci`, `perf`).
- Releases: `release/X.Y.Z` off `develop`, PR into `main` with a merge commit; the Release workflow tags `vX.Y.Z`. Then back-merge `main` into `develop`.
- Hotfixes: `hotfix/X.Y.Z` off `main`, PR into `main` with a merge commit, then back-merge into `develop`.
- CI rejects PRs whose branch name or target doesn't fit these rules (only `release/*` and `hotfix/*` may target `main`).
- Commit messages and PR titles use Conventional Commits: `<type>(<scope>): <summary>`, with the service as the scope. Work PRs are squash-merged, so the PR title becomes the commit on `develop`.

## Solution file

`Forum.slnx` uses the XML solution format. When adding a project or a root-level config file, register it there. Root config files are listed under `/solution-items/`.
