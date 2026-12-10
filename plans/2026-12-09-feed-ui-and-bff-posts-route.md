# Feed UI and the BFF posts route

Status: **implemented** on `feat/discussions-feed-ui`. Open questions 1-3 were settled on the defaults below (refetch the first page, whole email, toast). Mockup of every state: [design/feed/index.html](../design/feed/index.html).

## Context

The Discussions API (`POST /api/posts`, `GET /api/posts?limit&before`) is live, but nothing in the browser can reach it:

- The BFF's `ReverseProxy` section is empty (`"Routes": {}`), so `/api/posts` falls through to `MapFallback("/api/{**rest}")` and returns 404.
- The Angular client has only a welcome card (`Home`) and a sign-in error page (`Login`).

This slice connects the two: a signed-in user sees the newest posts, loads older ones, and publishes a post. Reporting is **out of scope** (it needs the Moderation service); the design leaves a place for it.

Decisions made with the user:
- Scope: the BFF route and the feed. The report dialog comes later, with Moderation.
- UI library: PrimeNG 22 with the Aura preset (already set up). State: Angular signals, no NgRx.

## Branch

`feat/discussions-feed-ui`, from `main`. PR title: `feat(frontend): show and create posts through the BFF`.

---

## 1. BFF: proxy `/api/posts` to Discussions

### Route and cluster (`src/Frontend/Forum.Bff/appsettings.json`)

```json
"ReverseProxy": {
  "Routes": {
    "posts": {
      "ClusterId": "discussions",
      "AuthorizationPolicy": "default",
      "Match": { "Path": "/api/posts/{**rest}" }
    }
  },
  "Clusters": {
    "discussions": {
      "Destinations": { "d1": { "Address": "http://discussions" } }
    }
  }
}
```

- `http://discussions` is resolved by Aspire service discovery (`AddServiceDiscoveryDestinationResolver`, already registered).
- `AuthorizationPolicy: default` means an anonymous call gets a 401 from the BFF and never reaches Discussions (the cookie scheme already answers 401, not a redirect).
- The path is kept as is (`/api/posts` on both sides): no path transform.
- The existing transforms already do the rest: drop the `Cookie` header, add `Authorization: Bearer <access token>`, and end the BFF session when the API answers 401.
- One route per bounded context, not a catch-all `/api/{**rest}`: an unknown path must stay a 404 at the BFF, and Moderation will add `/api/reports` as its own route.

### AppHost (`src/Forum.AppHost/AppHost.cs`)

- Give the `discussions` resource a variable and add `.WithReference(discussions).WaitFor(discussions)` to `bff`, so service discovery knows `http://discussions`.
- Update the comments that say "Not behind the BFF yet".

### Tests (`tests/Frontend/Forum.Bff.IntegrationTests`), written first

| Test | Expectation |
|------|-------------|
| `GET /api/posts` without a session | 401, and nothing is sent to the destination |
| `GET /api/posts` with a session | proxied; the destination sees `Authorization: Bearer …` and no `Cookie` header |
| `POST /api/posts` without `X-CSRF` | 400 from `CsrfHeaderMiddleware`, nothing is proxied |
| Destination answers 401 | BFF returns 401 and the session cookie is cleared |
| `GET /api/unknown` | 404 (the fallback still applies) |

The destination is a fake (an in-process test server or a `WireMock` stub) whose address replaces the cluster address through configuration.

---

## 2. Client: the feed

### Routes

| Path | Signed in | Signed out |
|------|-----------|------------|
| `/` | Feed page | Welcome card (unchanged) |
| `/login` | unchanged | unchanged |

`Home` decides which one to render from `auth.user()`. A route guard isn't needed for this: the BFF enforces access, and the page reacts to a 401.

### Files

```
src/app/features/posts/
  posts.api.ts            HttpClient calls; DTOs that mirror openapi.json
  posts.store.ts          signal store (below)
  feed.ts                 page: composer + list; the only component that injects the store
  post-composer.ts        textarea, counter, Post button; emits (submitted)
  post-item.ts            one post: avatar, author, relative time, content
  posts.store.spec.ts
  post-composer.spec.ts
  feed.spec.ts
```

`core/problem.ts` (new) reads a `ProblemDetails` body from an `HttpErrorResponse` and returns its `detail`/`title`, so every feature shows the API's own message.

### DTOs (`posts.api.ts`)

```ts
export interface PostSummary {
  id: string;
  authorId: string;
  authorName: string;
  content: string;
  createdAt: string; // ISO 8601
}
export interface PostsPage {
  items: PostSummary[];
  nextCursor: string | null;
}
export interface CreatePostResponse {
  id: string;
}

list(before?: string, limit = 20): Observable<PostsPage>   // GET /api/posts
create(content: string): Observable<CreatePostResponse>    // POST /api/posts
```

### Store (`posts.store.ts`)

A service provided by the `Feed` component (not root), so the list is fresh each time the page opens.

| Signal | Meaning |
|--------|---------|
| `items` | posts loaded so far, newest first |
| `nextCursor` | `null` on the last page; drives "Load more" |
| `status` | `'idle' \| 'loading' \| 'loadingMore' \| 'error'` |
| `error` | message for the list, or `null` |
| `publishing` | a `POST` is in flight |
| `blocked` | the API answered 403 to a create: this user may not post |

Methods: `loadFirst()`, `loadMore()`, `publish(content): Promise<boolean>`.

**After publishing**, the store fetches the first page again and replaces `items`. The API returns only the new post's ID, and the author name the server stores comes from the token, which the client doesn't see. Fetching one page is cheap and keeps the client from inventing data. (Alternative, see open questions: `CreatePost` returns the full `PostSummary`.)

**Paging**: `loadMore()` appends `page.items` and drops any ID already present (a post can only shift between pages when the first page is fetched again).

### Components (PrimeNG)

| Element | PrimeNG | Behaviour |
|---------|---------|-----------|
| Composer | `p-textarea` (`autoResize`, `rows=3`), `p-button` "Post" | Counter `n / 5000`, turns red over the limit. The button stays enabled; an empty, whitespace-only or too-long text shows an inline `p-message` and is not sent (the same rule as `PostContent`). `loading` on the button while publishing. The text is cleared only after a success. |
| Post | plain bordered row, `p-avatar` (`label` = first two letters of the name, `shape="circle"`) | Author name in bold, relative time (`2m`, `3h`, `9 Dec`) with the full date in a `title`. Content keeps line breaks (`white-space: pre-wrap`) and wraps long words (`overflow-wrap: anywhere`). Rendered as text, never as HTML. |
| List | one `div` with dividers between rows | Rows, not one `p-card` per post: easier to scan. |
| First load | `p-skeleton` × 3 rows | |
| More | `p-button` "Load more" (`text`, centred) | Hidden when `nextCursor` is `null`; shows `loading` while fetching. |
| Empty | text and the composer above it | "No posts yet. Write the first one." |
| Feedback | `p-toast` (added once to `App`) | "Post published" |

Layout: the existing 48rem column. Composer in a `p-card` at the top, the list below it.

### Wireframe

```
┌──────────────────────────────────────────────────────────┐
│ Forum                          alice@forum.test  Log out │  p-toolbar (unchanged)
└──────────────────────────────────────────────────────────┘
  ┌────────────────────────────────────────────────────┐
  │ ┌────────────────────────────────────────────────┐ │
  │ │ What's on your mind?                           │ │  p-textarea
  │ └────────────────────────────────────────────────┘ │
  │ 0 / 5000                                    [Post] │
  └────────────────────────────────────────────────────┘
  ┌────────────────────────────────────────────────────┐
  │ (BO) bob@forum.test · 2m                           │  post-item
  │      Anyone tried the new release yet?             │
  ├────────────────────────────────────────────────────┤
  │ (CA) carol@forum.test · 1h                         │
  │      Welcome everyone!                             │
  ├────────────────────────────────────────────────────┤
  │                   [Load more]                      │
  └────────────────────────────────────────────────────┘
```

A place for reporting later: each `post-item` gets a `⋯` button (`p-menu` popup) on the right of its header. It is **not** added in this slice.

### Error handling

| Answer | Where | UI |
|--------|-------|----|
| 400 on create | composer | inline `p-message severity="error"` with the API's `detail` |
| 403 on create | composer | `blocked = true`: the composer is replaced by `p-message severity="error"` "Your account is blocked, so you can't post." Reading still works. |
| 401 (any call) | app | the BFF has already ended the session: call `auth.load()`, so the page switches to the welcome card and the toolbar shows "Log in" |
| 400 on list | list | should not happen (the client sends a valid limit); treated as below |
| 5xx / network on list | list | `p-message severity="warn"` "We can't load posts right now." with a "Try again" button |
| 5xx / network on create | composer | inline error "Your post wasn't published. Try again."; the text is kept |

The 401 handling lives in one place: a new `unauthorizedInterceptor` in `core/` that calls `AuthService.load()` when an `/api` call returns 401 (not `/bff/user`, which is how `load()` itself learns the user is signed out).

### Theme: light and dark

The client gets a dark theme in this slice, on every page (toolbar, welcome card, login, feed).

- **PrimeNG**: Aura already ships both palettes. Switch it with a class instead of the default media query:
  ```ts
  providePrimeNG({ theme: { preset: Aura, options: { darkModeSelector: '.app-dark' } } })
  ```
  Dark is on while `<html>` has `app-dark`. Aura then uses zinc surfaces (`zinc-950` page, `zinc-900` cards) and `emerald-400` as primary.
- **`core/theme.service.ts`** (new, root): `mode = signal<'light' | 'dark'>`, `toggle()`. The first visit follows `prefers-color-scheme`; a choice is saved in `localStorage` (`forum-theme`) and wins from then on. An `effect` flips the class.
- **No flash of the wrong theme**: a few lines of inline script in `index.html` set `app-dark` before Angular starts, from the same rule.
- **Switch**: an icon `p-button` (`text`, `rounded`) in the toolbar, before the email: `pi pi-moon` in light, `pi pi-sun` in dark, `aria-label` "Switch to dark theme" / "Switch to light theme". It's there for signed-out visitors too.
- **Own CSS uses PrimeNG's tokens only** (`--p-surface-*`, `--p-text-color`, `--p-text-muted-color`, `--p-content-border-color`, `--p-primary-color`), never hex values, so both themes come for free. One exception: `--p-surface-N` keeps its number in both themes (in dark, `surface-50` is still a light grey), so the page background in `styles.css` needs a rule per theme: `body { background: var(--p-surface-50) }` and `.app-dark body { background: var(--p-surface-950) }`.
- **Avatar colours**: a tinted `p-avatar` per author picked from a fixed list by a hash of `authorId`, each with a light and a dark pair (see the mockup's `--avatar-*` tokens).
- Tests: `ThemeService` picks the system setting with nothing saved, a saved value over the system setting, and `toggle()` saves and flips the class.

The mockup has both themes: [design/feed/index.html](../design/feed/index.html), switch with the moon/sun button.

### Accessibility

- The composer's textarea has a visible label for screen readers (`aria-label="New post"`), and the counter is tied to it with `aria-describedby`.
- The list is a `<ul>` of `<li>` / `<article>` elements; the time is a `<time datetime="…">`.
- "Load more" moves focus to the first newly loaded post.

---

## 3. Tests (client, Vitest)

Written first, with `provideHttpClientTesting`:

- **store**: `loadFirst` fills `items` and `nextCursor`; `loadMore` sends `before=<nextCursor>`, appends, removes duplicates; `nextCursor: null` ends paging; `publish` posts the content and fetches the first page again; 400 sets the composer error; 403 sets `blocked`.
- **composer**: whitespace-only and 5001 characters are not emitted and show the error; the counter updates; the text is cleared only after a success.
- **feed**: the skeleton while loading; the empty state; "Load more" is hidden when `nextCursor` is `null`; the blocked message replaces the composer.
- **interceptor**: a 401 from `/api/posts` calls `AuthService.load()`; a 401 from `/bff/user` does not.

Manual check with the `run-forum` skill: sign in as two demo users, publish from each, page through more than 20 posts, take a screenshot of the feed.

---

## 4. Out of scope

- Reporting (`⋯` menu, report dialog, `409` "already reported"): with Moderation.
- Live updates (SignalR / polling) for new posts from other users. A "Refresh" is a page reload for now.
- Editing and deleting posts (target design only).
- Infinite scroll / virtual scroll: "Load more" fits keyset paging and is easier to test.

## 5. Open questions

1. **Should `CreatePost` return the full `PostSummary`?** It would let the client put the new post at the top without a second request. It changes `openapi.json` and the Postman collection. Default in this design: no, fetch the first page again.
2. **Author display**: `authorName` is the email in the prototype. Show it whole, or only the part before `@`? Default: whole (it is what the token carries).
3. **Toast or inline confirmation** after publishing? Default: toast, since the new post also appears at the top of the list.

## Acceptance criteria

- A signed-in user opens `/`, sees the 20 newest posts, and loads older ones until "Load more" disappears.
- They publish a post and it appears at the top; a blank post is refused in the browser, without a request.
- A blocked user sees the blocked message instead of the composer and can still read.
- A signed-out browser calling `/api/posts` gets 401 from the BFF.
- `dotnet test Forum.slnx` and `npm test` in `forum-client` pass; `dotnet csharpier check .` is clean.
