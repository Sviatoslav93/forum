---
name: run-forum
description: Run, start, stop and drive the Forum system (Aspire AppHost: Identity, Discussions, Moderation, BFF, Angular client) - sign in as a demo user, get an access token, create and list posts, report a user and watch them get blocked, take a screenshot of the web UI, check that a change works in the running app.
---

# Run the Forum

Paths are relative to the repo root. The whole system starts with the Aspire AppHost: PostgreSQL, RabbitMQ and Redis (Docker), Identity on :5300, Discussions on :5400, Moderation on :5500, BFF on :5200 and the Angular dev server on :4200.

You drive it in two ways:
- **API:** `.claude/skills/run-forum/driver.mjs` (Node, no dependencies) starts and stops the AppHost, signs in as a seeded demo user over HTTP, and calls the Discussions and Moderation APIs with the token.
- **Web UI:** `playwright-cli`, through the Angular client.

## Prerequisites

- .NET SDK 11 (`global.json`), Node, Docker running.
- `playwright-cli` on PATH (the repo's `playwright-cli` skill documents it); only needed for the UI.

## Run (agent path)

```bash
D=.claude/skills/run-forum/driver.mjs
node $D up                                   # starts the AppHost in the background, waits until all 5 are healthy (20-60 s)
node $D token                                # signs in as alice@forum.test, prints sub/name/aud/exp and the token
node $D create "Hello from the driver"       # POST /api/posts as alice → 201 { id }
node $D create "Bob says hi" bob@forum.test  # as another demo user
node $D list 2                               # GET /api/posts?limit=2, newest first, with nextCursor
node $D call GET "/api/posts?limit=0"        # any Discussions request → 400 "Limit must be 1-100."
node $D report <postId> carol@forum.test     # POST /api/reports as carol: report the post's author → 201 { id }
node $D report <postId> carol@forum.test Harassment "Insults in the thread"   # category and text
node $D reported bob@forum.test              # GET /api/reports/users/{id}: reports, count, threshold
node $D status                               # up/DOWN per service
node $D logs 80                              # tail of the AppHost log
node $D down                                 # stops the AppHost, removes leftover containers
```

- **Demo users:** `alice`, `bob`, `carol`, `dave`, `erin`, `frank` `@forum.test`, all with password `forum-demo`.
- **Tokens:** cached per user until expiry. The state file (pid, generated client secret, tokens) and the log are in `<os tmp>/forum-run/`.

- **Reports:** `report` defaults to category `Spam`. A second report by the same user about the same author → 409 "You have already reported this user."; reporting your own post → 400. A post created a moment ago may answer 404 for a second or two: Moderation learns about posts from the `PostCreated` event.

### Block demo

Pick an author nobody has blocked yet (frank is the usual one on a fresh volume; see the gotcha on permanent blocks):

```bash
id=$(node $D create "Something rude" frank@forum.test | grep -oE '[0-9a-f-]{36}')
for u in alice bob carol dave erin; do node $D report $id $u@forum.test; done
node $D reported frank@forum.test            # validReporterCount 5, thresholdReachedAt set
node $D token frank@forum.test               # fails: the account is locked
```

The 5th report raises `UserReportThresholdReached`; Identity locks the account and publishes `UserBlocked`; Discussions then rejects frank's posts (403) and Moderation rejects frank's reports (403).

### Web UI with playwright-cli

Element refs (`e8`, `f1e6`, ...) change between snapshots. Always take a `snapshot` and read the refs before you click.

```bash
playwright-cli open http://localhost:4200
playwright-cli snapshot                      # toolbar "Log in" button, e.g. e8
playwright-cli screenshot --filename=.playwright-cli/01-home.png
playwright-cli click e8                      # → Identity's "Sign in to the Forum" page on :5300
playwright-cli snapshot                      # Email / Password / "Sign in" refs, e.g. f1e6 f1e8 f1e9
playwright-cli fill f1e6 "alice@forum.test"
playwright-cli fill f1e8 "forum-demo"
playwright-cli click f1e9                    # → back on :4200, "Welcome back / Signed in as alice@forum.test"
playwright-cli screenshot --filename=.playwright-cli/02-signed-in.png
playwright-cli close
```

Screenshots land in `.playwright-cli/` (gitignored); look at them with the Read tool. Signed in, the home page is the feed: a "New post" textbox and "Post" button on top, the posts below (`app-post-item`, 20 a page) and a "Load more" button while older ones exist. The BFF proxies `/api/posts` to Discussions. Each post by someone else has a "More actions" (⋯) button; its menu has "Report", which opens a dialog (reason category, text, "Report"). Success shows a "Report sent" toast; a second report about the same author shows "You have already reported this user." in the dialog. Your own posts have no ⋯ button. The BFF proxies `/api/reports` to Moderation. The moon/sun button in the toolbar switches the theme (saved in `localStorage` as `forum-theme`).

## Run (human path)

`dotnet run --project src/Forum.AppHost` starts the same system with the Aspire dashboard; Ctrl+C stops it. The driver can't sign in against a system started this way ("No client secret: start the system with \"up\" first"), because the AppHost generated the BFF secret itself.

## Test

```bash
dotnet test Forum.slnx                       # unit + Testcontainers integration tests (needs Docker)
```

## Gotchas

- **The driver must start the system.** It passes its own `Parameters__bff-client-secret`, and Identity re-registers `forum-bff` with that secret on every start, so the driver can redeem codes. Against a system it didn't start, `token` stops with "No client secret: start the system with "up" first".
- **Fixed ports** (5300/5400/5500/5200/4200). If another AppHost is already running (yours, or one started from the IDE), `up` refuses: "Already answering: identity, discussions, client. Another AppHost is running...". Stop that one first. It is usually a `dotnet.exe` whose command line contains `Forum.AppHost`.
- **Killing the AppHost can leave the postgres container running.** Aspire doesn't always remove it after a hard kill. `down` removes this repo's session containers (label `usvc-dev.persistent=false`, mount `forum.apphost-*`) and keeps the `forum.apphost-*-postgres-data` volume, so posts and accounts survive restarts.
- **`playwright-cli` writes to `.playwright-cli/`** in the current folder (snapshots, console logs). It's gitignored at the repo root.
- **Expected noise in the UI:**
  - The "Invalid PrimeUI License" badge (bottom right) and its console warning.
  - A console 401 from `/bff/user` whenever nobody is signed in: that's how the client learns it's signed out.
- **Blocking is permanent and survives restarts.** When five distinct users have reported someone, Identity locks the account for good. The postgres data volume keeps that lock, so a demo user blocked in one run stays blocked in the next. To start clean, run `node $D down`, then `docker volume ls | grep forum.apphost` and remove the `-postgres-data` volume.
- **RabbitMQ** runs as the `messaging` container, with the management UI linked from the Aspire dashboard. To list the queues: `docker exec $(docker ps -qf name=^messaging) rabbitmqctl list_queues name messages`.
- **Redis** runs as the `redis` container and holds the BFF sessions (the user's tokens). To list them: `docker exec $(docker ps -qf name=^redis) redis-cli --scan --pattern "forum:bff:session:*"`. Signing out deletes the entry.
- **Git Bash rewrites `/api/...` arguments into Windows paths** (`http://localhost:5400C:/Program Files/Git/api/reports`). Prefix the command with `MSYS_NO_PATHCONV=1`, as in `MSYS_NO_PATHCONV=1 node $D call GET /api/posts`. A path with a query string (`"/api/posts?limit=0"`) is left alone.
- **The data volume persists.** Posts from earlier runs show up in `list`, so check for the ids you created rather than an exact list.

## Troubleshooting

| Symptom | Fix |
|---|---|
| `up` prints "waiting for: client" for a while | Normal: the Angular dev server is the last to answer. |
| `Token request failed: {"error":"invalid_client",...}` | The secret in the state file doesn't match the running Identity, e.g. after restarting the AppHost outside the driver. Run `node $D down`, then `node $D up`. |
| `docker ps` still shows `postgres-*` after stopping | `node $D down` again: it removes leftover containers even when the AppHost is already gone. |
