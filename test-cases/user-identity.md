# Test cases: user identity, BFF and Angular client

Feature: `feat/user-identity` (plan: `plans/user-identity.md`).

Legend: ✅ covered by an existing test · 🆕 proposed · P1 must-have · P2 nice-to-have.

---

## 1. Identity service: integration tests (`Forum.Identity.Api.IntegrationTests`)

### 1.1 Discovery and authorize endpoint

| ID | Case | Expected | Status |
|---|---|---|---|
| ID-01 | GET `/.well-known/openid-configuration` | authorize/token/endsession endpoints, `response_types=[code]`, S256, `email` scope, `prompt=create` | ✅ |
| ID-02 | Authorize with no session | 302 to `/Account/Login?ReturnUrl=/connect/authorize?...` | ✅ |
| ID-03 | Authorize with `prompt=create` | 302 to `/Account/Register`, and `prompt` is removed from the ReturnUrl | ✅ |
| ID-04 | Authorize without PKCE | 400 `invalid_request` (code_challenge) | ✅ |
| ID-05 | Authorize with `prompt=none` and no session | Redirect to `redirect_uri` with `error=login_required` and no code | 🆕 P1 |
| ID-06 | Authorize with `prompt=login` and a valid session | 302 to the login page (forces re-authentication) | 🆕 P2 |
| ID-07 | Authorize with `prompt=create` and a valid session | Still the register page, not a code | 🆕 P2 |
| ID-08 | Authorize with an unknown `client_id` | 400, no redirect | 🆕 P1 |
| ID-09 | Authorize with an unregistered `redirect_uri` | 400, no redirect to that URI | 🆕 P1 |
| ID-10 | Authorize with `code_challenge_method=plain` | Rejected (S256 only) | 🆕 P2 |
| ID-11 | Authorize as a form POST with `prompt=create` | Register page; ReturnUrl is a GET URL without `prompt` | 🆕 P2 |
| ID-12 | Authorize with unregistered scope `offline_access` | `invalid_scope` (no refresh tokens) | 🆕 P2 |

### 1.2 Token endpoint

| ID | Case | Expected | Status |
|---|---|---|---|
| TK-01 | Register, then exchange the code | Access token valid for issuer, JWKS and `aud=forum-api`; `sub` = user id; `expires_in` ≈ 3600 | ✅ |
| TK-02 | Wrong client secret | 401 `invalid_client` | ✅ |
| TK-03 | User locked out after the code was issued | 400 `invalid_grant` | ✅ |
| TK-04 | User **deleted** after the code was issued | 400 `invalid_grant` | 🆕 P1 |
| TK-05 | Same code redeemed twice | Second call gets 400 `invalid_grant` | 🆕 P1 |
| TK-06 | Wrong `code_verifier` | 400 `invalid_grant` | 🆕 P1 |
| TK-07 | `grant_type=client_credentials` / `refresh_token` / `password` | 400 `unsupported_grant_type` (or `unauthorized_client`) | 🆕 P1 |
| TK-08 | Token response | No `refresh_token` field | 🆕 P1 |
| TK-09 | Access token format | Signed JWS (3 segments, not JWE): an API can read it without a decryption key | 🆕 P1 |
| TK-10 | Scope `openid` only, without `email` | The ID token has `sub` but no `email` or `name`; the access token still has `email` | 🆕 P2 |
| TK-11 | Scope `profile` | The ID token has `name` = email | 🆕 P2 |

### 1.3 Login page (`/Account/Login`)

| ID | Case | Expected | Status |
|---|---|---|---|
| LG-01 | Wrong password, then the right one | "Invalid email or password.", then a code | ✅ |
| LG-02 | Locked-out user signs in with the correct password | "can't sign in right now" | ✅ |
| LG-03 | Authorize again with an existing session after lockout | `error=access_denied`, no code | ✅ |
| LG-04 | Unknown email | The same generic "Invalid email or password." (no user enumeration) | 🆕 P1 |
| LG-05 | 5 wrong passwords (`lockoutOnFailure: true`) | The account locks; the correct password is then refused | 🆕 P1 |
| LG-06 | `ReturnUrl=http://evil.example` | Redirects to `/`, not off-site | 🆕 P1 |
| LG-07 | Email typed in a different case (`ALICE@forum.test`) | Signs in | 🆕 P2 |
| LG-08 | Empty email, or an invalid email format | The page shows a validation error and nobody is signed in | 🆕 P2 |
| LG-09 | Identity cookie | `forum.identity`, HttpOnly, SameSite=Lax | 🆕 P2 |

### 1.4 Register page (`/Account/Register`)

| ID | Case | Expected | Status |
|---|---|---|---|
| RG-01 | Short password | "at least 8 characters", no user created | ✅ |
| RG-02 | Email already taken | "is already taken" | ✅ |
| RG-03 | Email already taken | Exactly **one** error, because DuplicateUserName is filtered out | 🆕 P2 |
| RG-04 | Password and ConfirmPassword differ | "The passwords don't match.", no user created | 🆕 P1 |
| RG-05 | Invalid email format | Validation error, no user created | 🆕 P2 |
| RG-06 | `ReturnUrl=//evil.example` | Redirects to `/` | 🆕 P1 |
| RG-07 | Successful registration | User is signed in, the second authorize pass issues a code, and `sub` = new user id | ✅ (implicit in TK-01) |

### 1.5 End session

| ID | Case | Expected | Status |
|---|---|---|---|
| ES-01 | Valid `id_token_hint` and registered post-logout URI | Redirects there, and the next authorize shows the login page | ✅ |
| ES-02 | Unregistered `post_logout_redirect_uri` | Rejected (400), with no open redirect | 🆕 P1 |
| ES-03 | No `post_logout_redirect_uri` | Signs out and lands on `/` | 🆕 P2 |

### 1.6 Seeders

| ID | Case | Expected | Status |
|---|---|---|---|
| SD-01 | Demo users alice and frank sign in with `forum-demo` | Code issued | ✅ |
| SD-02 | All 6 demo users exist (alice, bob, carol, dave, erin, frank) | 6 users | 🆕 P2 |
| SD-03 | DemoUserSeeder runs twice | Idempotent: no error, no duplicates | 🆕 P1 |
| SD-04 | Non-Development environment | No demo users seeded | 🆕 P2 |
| SD-05 | ClientSeeder restarts with a **rotated secret** | The old secret is rejected and the new one works (update path) | 🆕 P1 |
| SD-06 | ClientSeeder with `ClientId` or `ClientSecret` missing | Startup fails with a clear message | 🆕 P2 |

---

## 2. BFF: integration tests (`Forum.Bff.IntegrationTests`)

### 2.1 CSRF middleware

| ID | Case | Expected | Status |
|---|---|---|---|
| CS-01 | GET `/bff/user`, POST `/bff/logout`, GET/POST `/api/*` without the header | 400 mentioning X-CSRF | ✅ |
| CS-02 | No header, with a session | 400 | ✅ |
| CS-03 | `X-CSRF: 0`, `true` or empty | 400 (only `1` is accepted) | 🆕 P1 |
| CS-04 | Path in other casing: `/API/x`, `/Bff/user` | Still 400 | 🆕 P1 |
| CS-05 | **POST** `/bff/login` or `/bff/register` without the header | 400 (only GET is exempt) | 🆕 P1 |
| CS-06 | `/apix`, `/bffoo`, `/`, `/posts/3` without the header | Not blocked (SPA) | 🆕 P2 |
| CS-07 | `/signin-oidc` without the header | Not blocked | 🆕 P2 |

### 2.2 Login, register and returnUrl

| ID | Case | Expected | Status |
|---|---|---|---|
| RU-01 | `/bff/login` | 302 to authorize with code, S256, client_id, redirect_uri, and no prompt | ✅ |
| RU-02 | `/bff/register` | 302 to authorize with `prompt=create` | ✅ |
| RU-03 | Local returnUrl `/posts/3?tab=reports` | Accepted | ✅ |
| RU-04 | `http://`, `//`, `/\`, `/\t/`, `/\r\n/`, `evil.example` | 400 on both endpoints | ✅ |
| RU-05 | No returnUrl or an empty one | Accepted; RedirectUri = `/` | 🆕 P2 |
| RU-06 | `IsLocalUrl` unit tests (theory over the same vectors plus `/`, `/a//b`, `/%2F%2Fevil`) | Matches ASP.NET Core `IsLocalUrl` | 🆕 P2 |
| RU-07 | Scope requested | Includes `openid` and `email` | 🆕 P2 |

### 2.3 Sign-in callback and session

| ID | Case | Expected | Status |
|---|---|---|---|
| SS-01 | Callback with `error=access_denied` or a bad state | 302 to `/login?error=signin` | ✅ |
| SS-02 | Failed callback where the original returnUrl was `/posts/3` | `/login?error=signin&returnUrl=posts%2F3` | 🆕 P1 |
| SS-03 | `SignInFailedUrl` unit tests: pathBase, non-local RedirectUri dropped, `/` gives no returnUrl | As described | 🆕 P2 |
| SS-04 | Session cookie | `forum.session`, HttpOnly, SameSite=Strict, `/bff/user` hides the tokens | ✅ |
| SS-05 | Session cookie is non-persistent | No `Expires`/`Max-Age` attribute | 🆕 P1 |
| SS-06 | `OnTokenValidated` with `expires_in=60` | `/bff/user` `expiresAt` ≈ now+60s; after expiry, 401 | 🆕 P1 |
| SS-07 | `/bff/user` with no session | 401 (never a redirect to the IdP) | ✅ |
| SS-08 | `/bff/user` with a session | `{ email, expiresAt }` | ✅ (partly; `expiresAt` isn't asserted) |

### 2.4 Logout

| ID | Case | Expected | Status |
|---|---|---|---|
| LO-01 | Logout with a session | 200 with logoutUrl (client_id, id_token_hint, post_logout_redirect_uri); `/bff/user` then returns 401 | ✅ |
| LO-02 | Provider unreachable | 200, `logoutUrl: null`, session ended | ✅ |
| LO-03 | Logout **without** a session | 200, and logoutUrl has no `id_token_hint` (confirm this is the intended behaviour) | 🆕 P2 |
| LO-04 | GET `/bff/logout` | Doesn't sign out (404/405) | 🆕 P2 |
| LO-05 | Logout clears the cookie | `Set-Cookie: forum.session=; expires=<past>` | 🆕 P2 |

### 2.5 YARP transforms (need a test route plus a fake downstream API)

| ID | Case | Expected | Status |
|---|---|---|---|
| YP-01 | Proxied request with a session | Downstream gets `Authorization: Bearer <access_token>` | 🆕 P1 |
| YP-02 | Proxied request | Downstream gets **no** `Cookie` header | 🆕 P1 |
| YP-03 | Downstream returns 401 | BFF passes the 401 on, the session ends, and `/bff/user` returns 401 | 🆕 P1 |
| YP-04 | Downstream returns 403/500 | Session kept | 🆕 P2 |
| YP-05 | Anonymous request to a route with `AuthorizationPolicy: default` | 401, not forwarded | 🆕 P2 |

### 2.6 Static files and fallback

| ID | Case | Expected | Status |
|---|---|---|---|
| SF-01 | Unknown `/api/*` or `/bff/*` | 404, not the SPA | ✅ |
| SF-02 | Deep link `/posts/3` | 200 `index.html` | 🆕 P2 |
| SF-03 | Startup without `Auth:Authority`, `Auth:ClientId` or `Auth:ClientSecret` | Fails with a clear message | 🆕 P2 |

---

## 3. Angular client (Vitest)

| ID | Case | Expected | Status |
|---|---|---|---|
| NG-01 | `load()` with 200 | User set, `X-CSRF: 1` sent | ✅ |
| NG-02 | `load()` with 401 | `user=null`, `loaded=true` | ✅ |
| NG-03 | `load()` with 500 | Rejects | ✅ |
| NG-04 | `csrfInterceptor` on any request (POST, `/api/x`) | Adds `X-CSRF: 1` | 🆕 P1 |
| NG-05 | `login('/posts/3')` | `location.assign('/bff/login?returnUrl=%2Fposts%2F3')` | 🆕 P1 |
| NG-06 | `register()` | `location.assign('/bff/register?returnUrl=%2F')` | 🆕 P1 |
| NG-07 | `logout()` with `logoutUrl` | POSTs `/bff/logout`, clears the user, navigates to logoutUrl | 🆕 P1 |
| NG-08 | `logout()` with `logoutUrl: null` | Navigates to `/` | 🆕 P1 |
| NG-09 | `logout()` with a 500 | Rejects, user **not** cleared (confirm this is the intended behaviour) | 🆕 P2 |
| NG-10 | Home, signed in | Shows `[data-testid=user-email]`, no login button | 🆕 P1 |
| NG-11 | Home, signed out | "Log in" and "Register" buttons; clicking them calls `login()` and `register()` | 🆕 P1 |
| NG-12 | Login page with `?error=signin` | Shows the error message | 🆕 P2 |
| NG-13 | Login page "Try again" with `returnUrl=posts/3` | `login('/posts/3')`; with no returnUrl, `login('/')` | 🆕 P2 |
| NG-14 | Routes: `/unknown` | Redirects to `/` | 🆕 P2 |

---

## 4. End-to-end / acceptance (manual checklist, or Playwright later)

| ID | Case | Expected |
|---|---|---|
| E2E-01 | `dotnet run --project src/Forum.AppHost` | Postgres, Identity, BFF and Angular all healthy |
| E2E-02 | Register a new user | Back in Angular, home shows the email |
| E2E-03 | Log in as alice, log out, log in as bob | Password is asked again and home shows bob |
| E2E-04 | DevTools → Application | No token in local or session storage; only the `forum.session` cookie on the app origin |
| E2E-05 | `curl /api/x` without X-CSRF; `curl /bff/user` with the header but no cookie | 400; 401 |
| E2E-06 | Logout through the Angular dev server (`:4200`) | IdP redirects back to `:4200/`, not `:5200/` (`post_logout_redirect_uri` is built from `Request.Host`, which depends on the proxy) |
| E2E-07 | Cancel on the IdP or open a stale callback | App's `/login?error=signin` page, not a 500 |

---

## Open questions

1. **LO-03:** `/bff/logout` works without a session. Is that intended, or should it return 401?
2. **NG-09:** if logout fails, the client keeps showing the user. Is that acceptable?
3. **LG-05:** every demo user shares one password, so 5 typos lock a demo user for 5 minutes. Is that wanted in dev?
4. **YP-\***: the YARP tests need a test-only route and a fake downstream in `BffWebApplicationFactory`. Is that worth doing now, or should it wait for the first API slice?
