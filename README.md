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
src/
  Forum.AppHost/              Aspire AppHost: starts everything below
  common/
    Forum.BuildingBlocks.*/   DDD and CQRS building blocks
    Forum.Contracts/          integration events (the published language)
    Forum.ServiceDefaults/    telemetry, health checks, service discovery
  Identity/
    Forum.Identity.Api/       OpenID Connect server (OpenIddict + ASP.NET Core Identity, PostgreSQL)
  Discussions/
    Forum.Discussions.Api/    posts: create and list, deny blocked authors (PostgreSQL)
  Frontend/
    Forum.Bff/                backend for frontend: session cookie, sign-in, CSRF check, API proxy (YARP)
    forum-client/             Angular + PrimeNG single-page app
tests/                        unit tests, and integration tests on Testcontainers PostgreSQL
docs/                         architecture diagram and glossary
```

### Sign-in

The browser talks only to the BFF and never holds a token. `/bff/login` and `/bff/register` send the browser to the identity server's own pages, using the authorization code flow with PKCE. The BFF swaps the code for tokens and keeps them in the encrypted, HttpOnly `forum.session` cookie (`SameSite=Strict`). That cookie expires with the one-hour access token, because there are no refresh tokens yet. Every `/api/**` and `/bff/**` call must carry `X-CSRF: 1`. Later, the BFF will proxy `/api/**` to the forum services with `Authorization: Bearer <token>`.

### Discussions

One project, with its layers kept apart in folders, and each use case as a vertical slice:

```
Domain/           Post (aggregate), PostContent and AuthorName (value objects), ports (IPostRepository, IBlockedAuthors)
Features/         one folder per use case: its command or query, handler and endpoint
  CreatePost/     POST /api/posts            → 201 { id }
  ListPosts/      GET  /api/posts?limit=20&before=<nextCursor>  → { items, nextCursor }
  OnUserBlocked/  UserBlockedConsumer: Identity's UserBlocked → the author may no longer post
Infrastructure/   EF Core (PostgreSQL), outbox, JWT bearer auth, Result → ProblemDetails
```

- Every endpoint needs an access token from Identity (audience `forum-api`). The author is the token's `sub`, never a field of the request.
- Errors are `Result` values and become problem responses: validation 400, blocked author 403.
- Creating a post writes `PostCreated` to the `outbox_messages` table in the same transaction (transactional outbox), so Moderation can later keep its own copy of the post as evidence. No broker yet: the RabbitMQ relay, and the consumer that delivers `UserBlocked`, come in a later slice. Until then, tests call `UserBlockedConsumer` directly.
- A block is enforced here too, not only at Identity, because a blocked user's token stays valid until it expires. Existing posts of a blocked author stay visible.
- The list pages by post ID: IDs are Guid v7, so they grow with time. Paging by ID stays stable while new posts arrive, unlike `OFFSET`. Two posts created in the same millisecond may come out in either order.

## Prerequisites

- .NET SDK 11.0.100 or a later 11.0.x feature band (pinned in [global.json](global.json))
- Docker (PostgreSQL for the AppHost and for the integration tests)
- Node.js 22+ and npm (Angular client)

## Getting started

```bash
# restore local development tools (CSharpier, dotnet-ef)
dotnet tool restore

# build and test
dotnet build Forum.slnx
dotnet test Forum.slnx

# Angular unit tests
cd src/Frontend/forum-client && npm install && npx ng test --watch=false
```

## Run it

```bash
dotnet run --project src/Forum.AppHost
```

This starts PostgreSQL, Identity (http://localhost:5300), Discussions (http://localhost:5400), the BFF (http://localhost:5200) and the Angular dev server. Open **http://localhost:4200**. The dev server proxies `/bff`, `/api` and the OpenID Connect callbacks to the BFF.

Demo accounts are seeded in Development and all use the password `forum-demo`: `alice@forum.test`, `bob@forum.test`, `carol@forum.test`, `dave@forum.test`, `erin@forum.test` and `frank@forum.test`. You can also register a new account.

`npm run build` in `src/Frontend/forum-client` writes the production build to `src/Frontend/Forum.Bff/wwwroot`. The BFF serves it from there.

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
