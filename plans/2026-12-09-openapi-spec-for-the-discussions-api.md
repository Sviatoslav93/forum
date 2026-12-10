# OpenAPI spec for the Discussions API

## Context

The Discussions API (`POST`/`GET /api/posts`) has no machine-readable description. Nothing in the repo produces OpenAPI yet. The user chose:

- **Generated and committed.** The spec is generated from the endpoints with the built-in `Microsoft.AspNetCore.OpenApi`. The service serves it, and every build also writes it to a file in the repo. PRs then show API changes, and the file can't drift from the code.
- **Scalar UI in Development**, linked from the Aspire dashboard.

Today the endpoints return `IResult`, so they carry no response metadata. A generated spec would be nearly empty until the endpoints declare their responses.

## Changes

### Packages (`Directory.Packages.props`, Discussions csproj)
- Add `Microsoft.AspNetCore.OpenApi` 11.0.0 (generates the document and maps `/openapi/v1.json`).
- Add `Microsoft.Extensions.ApiDescription.Server` 11.0.0 (writes the spec at build time; `PrivateAssets=all`).
- Add `Scalar.AspNetCore` (look up the latest stable version on nuget.org when implementing).
- In `Forum.Discussions.Api.csproj`:
  - `<OpenApiDocumentsDirectory>$(MSBuildProjectDirectory)</OpenApiDocumentsDirectory>`
  - `<OpenApiGenerateDocumentsOptions>--file-name openapi</OpenApiGenerateDocumentsOptions>`
  - The result is `src/Discussions/Forum.Discussions.Api/openapi.json`, which is committed.

### Build-time generation must start without real config
At build time the generator runs `Program` up to `Build()`. `AddDiscussionsDb` and `AddDiscussionsAuthentication` would then throw, because the connection string and `Auth:Authority` are missing.

The services can't simply be skipped. Minimal APIs would then treat the handler parameters (`ICommandHandler<...>`) as the request body and the spec would be wrong.

Fix: new `Infrastructure/Http/OpenApiSetup.cs` with:
- `IsBuildTimeGeneration`, true when `Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider"` (the documented check).
- `AddDiscussionsOpenApi(builder)`:
  - At build time it first adds in-memory placeholders for `ConnectionStrings:discussions-db` and `Auth:Authority`. Nothing ever connects with them.
  - It then calls `AddOpenApi()` with a document transformer.
  - The transformer sets title and version ("Forum Discussions API", v1) and adds a `Bearer` JWT security scheme.
  - An operation transformer adds the bearer requirement to every operation that has authorization metadata.
- `MapDiscussionsOpenApi(app)`: in Development only, `MapOpenApi()` and `MapScalarApiReference()`. Both are anonymous; the committed file is the public copy.

`Program.cs` calls `AddDiscussionsOpenApi()` before `AddDiscussionsDb()`, and `MapDiscussionsOpenApi()` next to `MapFeatures()`.

### Endpoints declare their responses
- `ErrorResults.ToProblem` returns `ProblemHttpResult` instead of `IResult`. That is the same response with a concrete type, and it lets the endpoints use typed result unions.
- `CreatePostEndpoint.HandleAsync` returns `Task<Results<Created<Response>, UnauthorizedHttpResult, ProblemHttpResult>>`. Mapping adds:
  - `.WithName("CreatePost")`, `.WithSummary(...)`
  - `.ProducesProblem(400)` and `.ProducesProblem(403)` (blocked author)
- `ListPostsEndpoint.HandleAsync` returns `Task<Results<Ok<PostsPage>, ProblemHttpResult>>`. Mapping adds:
  - `.WithName("ListPosts")`, `.WithSummary(...)`
  - `.WithDescription(...)` for `limit` (1–100, default 20) and `before` (the previous page's `nextCursor`)
  - `.ProducesProblem(400)`
- `FeatureSetup.MapFeatures` puts the group under `.WithTags("Posts")` and `.ProducesProblem(401)` (any request without a valid token).

### AppHost
On the `discussions` resource, add a dashboard link to `/scalar`. Use `WithUrlForEndpoint("http", ...)`, or `WithUrl` if that fits better; check the Aspire 17 API when implementing.

### CI (`.github/workflows/ci.yml`)
After **Build**, add a step "Check OpenAPI spec is up to date": `git diff --exit-code -- '*openapi.json'`. If someone changes an endpoint without committing the regenerated spec, the PR fails.

### Docs
- README, Discussions section: where the spec lives, that the build regenerates it and it must be committed, and the `/scalar` page in Development.
- CLAUDE.md, Commands or Build constraints: one line saying the build regenerates `openapi.json` and it should be committed with endpoint changes.

## Tests (TDD: write first, see them fail)
New `OpenApiTests` in `tests/Discussions/Forum.Discussions.Api.IntegrationTests`. The factory already runs in Development.
- `GET /openapi/v1.json` without a token returns 200.
- The document has `paths["/api/posts"]` with `get` and `post`, operationIds `ListPosts` and `CreatePost`, and a `Bearer` security scheme.
- `post` lists responses 201, 400, 401 and 403. `get` lists 200, 400 and 401, plus the `limit` and `before` query parameters.

Existing endpoint tests guard the switch to typed results, because the responses must not change.

## Verification
1. `dotnet build Forum.slnx -c Release` writes `src/Discussions/Forum.Discussions.Api/openapi.json`. Read it to check paths, schemas (`Request`, `Response`, `PostsPage`, `PostSummary`), responses and security.
2. Run the CI steps locally: `dotnet csharpier check .`, the Release build, `dotnet test Forum.slnx -c Release --no-build`, then `git diff --exit-code -- '*openapi.json'` after committing.
3. Aspire smoke test:
   - Run the AppHost.
   - The `discussions` resource shows the Scalar link.
   - `/scalar` loads, and `/openapi/v1.json` returns the same paths as the committed file.
   - Stop the AppHost.

## Files
- `Directory.Packages.props`, `src/Discussions/Forum.Discussions.Api/Forum.Discussions.Api.csproj`
- `src/Discussions/Forum.Discussions.Api/Program.cs`, new `Infrastructure/Http/OpenApiSetup.cs`, `Infrastructure/Http/ErrorResults.cs`
- `Features/CreatePost/CreatePostEndpoint.cs`, `Features/ListPosts/ListPostsEndpoint.cs`, `Features/FeatureSetup.cs`
- New `src/Discussions/Forum.Discussions.Api/openapi.json` (generated)
- `src/Forum.AppHost/AppHost.cs`, `.github/workflows/ci.yml`, `README.md`, `CLAUDE.md`
- New `tests/Discussions/Forum.Discussions.Api.IntegrationTests/OpenApiTests.cs`
