# Account page: my account, my standing, my reports

Mockup: [design/account/index.html](../design/account/index.html).

## User stories

- As a user, I want to see information about my account.
- As a user, I want to see information about reports: the ones I submitted and the ones about me.

## Decisions

| Topic | Decision |
|-------|----------|
| Reports shown | Two tabs: **Reports I submitted** and **Reports about me**. |
| Privacy of reports about me | No reporter and no free-text reason, because the text can give the reporter away. The page shows the category, the status, the cited post (the user's own), the AI verdict (rule, rationale, rules version) and the date. |
| Threshold | Shown as a standing meter with one segment per report the threshold needs: *Good standing*, *At risk* (≥ 60 % of the threshold), *Blocked*. |
| Account info | Email and user ID (from the session, `/bff/user`), session expiry, Active/Blocked (Moderation), and post count (Discussions). No "member since": Identity doesn't store it. |
| Status words | Pending → *In review*, Valid → *Upheld* (submitted) or *Counts against you* (about me), Rejected → *Not upheld*. |

## Backend

All three new reads are scoped to the token's `sub`, so a user can only ever read their own data. They are reached through the existing BFF routes (`/api/reports/**`, `/api/posts/**`), so the BFF doesn't change.

### Moderation: `GET /api/reports/me` (slice `GetMyStanding`)

```
200 { blocked, blockedAt?, validReporterCount, pendingCount, blockThreshold, thresholdReachedAt?,
      reports: [ { id, category, status, submittedAt, post: { id, excerpt }, assessment? } ] }
```

- 200 with zeros and `reports: []` when nobody has reported the user (unlike support's 404).
- `blocked`/`blockedAt` come from the `blocked_users` read model.
- No `reporterId` and no `text`: the response record has no such fields, so they can't leak by accident. An integration test asserts that the JSON lacks them.
- The excerpt comes from `post_snapshots` (the first 280 characters).

### Moderation: `GET /api/reports/submitted` (slice `ListMySubmittedReports`)

```
200 { items: [ { id, reportedUser: { id, name? }, category, text, status, submittedAt,
                 post: { id, excerpt }, assessment? } ] }
```

- Newest first. A reporter makes at most one report per user, so the list is small. It is not paged for now.
- It is a read-side query over `reports` filtered by `reporter_id`, joined to `post_snapshots`. A new index on `reports(reporter_id)` is needed (migration), because the existing unique index leads with `reported_user_id`.
- **Reported user's name.** Moderation doesn't know names. Add `AuthorName` to the `PostCreated` contract and to `PostSnapshot` (nullable column, migration). Snapshots taken before the change show "a user". Discussions already holds `AuthorName`.

### Discussions: `GET /api/posts/mine/count` (slice `CountMyPosts`)

```
200 { count }
```

### Shared

- Regenerate `openapi.json` for Discussions and Moderation, and update the Postman collection.

## Client (`forum-client`)

- Route `/account` (title "My account · Forum") behind a new `authGuard`, which redirects a signed-out user to `/`.
- `pages/account/account.ts` holds the page. `features/account/`:
  - `account.api.ts`: the three calls, with types that mirror `openapi.json`.
  - `account.store.ts`: three independent signal states (loading, loaded, error). One failed call doesn't blank the others (mockup state 6).
  - `account-summary.ts`, `standing-meter.ts` (`p-metergroup`), `report-card.ts` (one item, two variants).
- `p-tabs`, `p-tag`, `p-badge`, `p-skeleton`, `p-message`. The status-word mapping and the standing level (`good | atRisk | blocked`) are pure functions with unit tests.
- In the toolbar, the email becomes a `routerLink="/account"` with `routerLinkActive`. The report-sent toast gets a "See its status" link.
- The pending state isn't polled. The page reloads its data when it is opened.

## Tests (TDD)

- **Moderation unit tests:** mapping to views, redaction, and the standing when nobody has reported the user.
- **Moderation integration tests:** `/me` and `/submitted` return only the caller's data, the `/me` JSON has no `text` or `reporterId`, the blocked flag after `UserBlocked`, 401 without a token.
- **Discussions integration test:** the count covers only the caller's posts.
- **Angular specs:** guard, store (partial failure), standing level, status words, empty states.

## Out of scope

Paging the report lists, live updates while a report is in review, appealing a block, a support role.
