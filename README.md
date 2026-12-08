# Forum

A forum application where logged-in users post messages. Customer support needs a reporting feature to help identify inappropriate content.

## Features

- **Posting**: logged-in users create and read messages.
- **Content reporting**: users report messages they find inappropriate. Customer support reviews the reports to find and act on problematic content.

## Architecture

The application is built as .NET microservices and follows these principles:

- **Domain-Driven Design (DDD)**: each service owns a bounded context with its own domain model.
- **CQRS**: commands that change state are separate from queries that read it.
- **Event-driven**: services communicate through integration events, not direct calls.
- **Test-Driven Development (TDD)**: behaviour is driven by tests first.
- **Result pattern**: expected user errors are returned as `Result` values ([Sviatoslav93.FunctionalPrimitives](https://www.nuget.org/packages/Sviatoslav93.FunctionalPrimitives)), not thrown as exceptions.

## Repository layout

```
src/            application services
  common/       shared building blocks
tests/          automated tests
docs/           documentation
```

## Prerequisites

- .NET SDK 11.0.100 or a later 11.0.x feature band (pinned in [global.json](global.json))

## Getting started

```bash
# restore local development tools (CSharpier, dotnet-ef)
dotnet tool restore

# build and test
dotnet build Forum.slnx
dotnet test Forum.slnx
```

## Development tools

Local tools are versioned in [.config/dotnet-tools.json](.config/dotnet-tools.json):

| Tool       | Usage                       | Purpose                  |
|------------|-----------------------------|--------------------------|
| CSharpier  | `dotnet csharpier format .` | Code formatting          |
| dotnet-ef  | `dotnet ef migrations add`  | EF Core migrations       |

Run `dotnet csharpier check .` to check formatting without changing files.

Package versions are managed centrally in [Directory.Packages.props](Directory.Packages.props), and shared build settings are in [Directory.Build.props](Directory.Build.props).

## Contributing

The repo follows GitHub Flow. See [CONTRIBUTING.md](CONTRIBUTING.md) for branch naming, commit messages and the pull request process.
