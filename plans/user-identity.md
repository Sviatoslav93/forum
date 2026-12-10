# Task: user identity, BFF and Angular client

The first vertical slice. A user can register, log in and log out in an Angular app. The app talks only to a BFF, and the BFF signs the user in through our own OpenID Connect server. No forum features yet.

Reference implementation: [tasker `feature/rework-001`](https://github.com/Sviatoslav93/tasker/tree/feature/rework-001), in `src/Identity/Tasker.Identity` and `src/Frontend/Tasker.Bff`. Port it, don't redesign it.

## Scope

1. **Aspire AppHost and ServiceDefaults:** `Forum.AppHost`, `Forum.ServiceDefaults`, PostgreSQL (one `identity` database for now).
2. **Identity service (`Forum.Identity.Api`)**
   - ASP.NET Core Identity on PostgreSQL (`UseNpgsql`) and OpenIddict 7 (core + server, EF Core stores).
   - Authorization code flow with PKCE only. Endpoints `connect/authorize`, `connect/token`, `connect/endsession`. Scopes `email` and `profile`. Support `prompt=create` for registration.
   - Signed JWT access tokens that are not encrypted, last 1 hour, and have no refresh tokens. `sub` is the user ID, with a fixed API audience.
   - Razor Pages: `Account/Login` and `Account/Register`.
   - `ClientSeeder`: registers the BFF as a confidential client from configuration.
   - Seed demo users with one known dev password: `alice`, `bob`, `carol`, `dave`, `erin`, `frank`. The five-reporter demo needs six users.
   - `CanSignInAsync` and `IsLockedOutAsync` checks in `authorize` and `token`. Blocking will plug in here later by setting Identity lockout.
3. **BFF (`Forum.Bff`)**
   - Cookie session (`forum.session`: HttpOnly, `SameSite=Strict`, expires with the access token) plus the OIDC handler as a confidential client (code, PKCE, `SaveTokens`).
   - `/bff/login`, `/bff/register`, `/bff/logout`, `/bff/user`.
   - `CsrfHeaderMiddleware`: `X-CSRF: 1` is required on `/api/**` and `/bff/**`. Sign-in navigations are exempt.
   - YARP set up with no routes yet. The transforms are in place: remove `Cookie`, add `Authorization: Bearer`, and end the session on a 401.
   - Serves the Angular build, with an `index.html` fallback. Unknown `/api` and `/bff` paths return 404.
4. **Angular client (`src/Frontend/forum-client`)**
   - Pages: home (shows the signed-in user or a login button), login error page.
   - An HTTP interceptor adds `X-CSRF: 1`. An auth service calls `/bff/user`. Login and register are full-page navigations.
   - Aspire runs the Angular dev server, with a proxy so that `/bff` and `/api` go to the BFF.

## Out of scope

Forum posts, reports, blocking, refresh tokens, production certificates, and Key Vault.

## Acceptance criteria

- `dotnet run --project src/Forum.AppHost` starts PostgreSQL, Identity, the BFF and Angular.
- Register a new user → redirect back to Angular → the home page shows the user's email.
- Log in as a seeded user, log out, and log in as another user.
- The browser has no token in storage, only the `forum.session` cookie.
- `/api/**` without `X-CSRF` → 400. `/bff/user` without a session → 401.
- Tests:
  - integration tests for Identity: token exchange for a locked-out user fails;
  - integration tests for the BFF: CSRF middleware, and `returnUrl` must be a local URL.
- `dotnet build` passes, with warnings treated as errors, and `dotnet csharpier check .` passes.

## Decisions to confirm

- Use emails or plain usernames for the seeded users? Tasker uses the email as the username.
- Angular version and styling: plain CSS or Angular Material?
