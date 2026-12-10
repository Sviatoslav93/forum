# Smoke tests (manual)

Run these by hand before every release. They cover the main flows end to end through the web UI: signing up and in, posting, reporting, and blocking an account after five reports. Each case should take a minute or two; the whole suite takes about 30 minutes.

A release is blocked if any **P1** case fails. A failed **P2** case needs a ticket and a decision before the release goes out.

## Setup

1. Start the system: `dotnet run --project src/Forum.AppHost`. For the AI-assessment cases (section F), leave assessment on; for everything else you can add `-- Moderation:Assessment=false` to make reports count at once.
2. Open the Aspire dashboard (its URL is printed in the console) and wait until every resource is **Running** and healthy.
3. Open the web client at **http://localhost:4200**.
4. Use two browser windows that don't share cookies (a normal window and a private one, or two browser profiles), so two users can be signed in at once.

### Test data

| Who | Account | Notes |
|-----|---------|-------|
| Reporters | `alice@forum.test`, `bob@forum.test`, `carol@forum.test`, `dave@forum.test`, `frank@forum.test` | Demo users seeded in Development. The password is `Identity:DemoUsers:Password` in `src/Forum.Identity.Api/appsettings.Development.json`. |
| Target | `smoke-<yyyymmdd>-<n>@forum.test`, password of 8+ characters | **Register a new one for every run.** A user can report another only once, and blocking is permanent, so the demo users can't be reused as the target. |

To find a user's ID, sign in as that user and open **http://localhost:4200/bff/user**. To see the reports about a user (the support view), call `GET /api/reports/users/{userId}` with the Postman collection in `postman/`, or open http://localhost:4200/api/reports/users/{userId} in a signed-in tab.

## A. System health

| ID | Pri | Steps | Expected |
|----|-----|-------|----------|
| SMK-A1 | P1 | Open the Aspire dashboard. | PostgreSQL, RabbitMQ, Identity, Discussions, Moderation, the BFF and the Angular client are all Running and healthy (and Ollama, if assessment is on). No resource is restarting. |
| SMK-A2 | P1 | Open http://localhost:4200 while signed out. | The page shows "Welcome to the Forum" with **Log in** and **Register**. No "We can't reach the server" warning. The browser console has no errors. |
| SMK-A3 | P2 | Click the moon/sun icon in the toolbar, then reload. | The theme switches between light and dark and stays switched after reload. |

## B. Registration and sign-in

| ID | Pri | Steps | Expected |
|----|-----|-------|----------|
| SMK-B1 | P1 | Click **Register**. Enter the new target email, a password of 8+ characters, and the same password again. Click **Create account**. | You are back on the forum, signed in: the toolbar shows the new email and **Log out**, and the feed with the post box is shown. |
| SMK-B2 | P2 | On the register page, enter two different passwords. | The account isn't created; the page says "The passwords don't match." |
| SMK-B3 | P2 | Register again with an email that already exists. | The account isn't created and the page shows an error. |
| SMK-B4 | P1 | Click **Log out**. | The welcome card is back and the toolbar shows **Log in** / **Register**. Reloading keeps you signed out, and **Log in** asks for credentials again (it doesn't sign you straight back in). |
| SMK-B5 | P1 | Click **Log in**, sign in as alice. | The toolbar shows `alice@forum.test` and the feed loads. |
| SMK-B6 | P1 | Sign in with a wrong password. | You stay on "Sign in to the Forum" with "Invalid email or password." |
| SMK-B7 | P1 | Signed in as alice, reload the page, then open http://localhost:4200 in a new tab of the same window. | You stay signed in in both tabs. |

## C. Posts

| ID | Pri | Steps | Expected |
|----|-----|-------|----------|
| SMK-C1 | P1 | Signed in, look at the feed. | Posts load (a loading skeleton may flash first) with author name, initials avatar and relative time ("now", "5m", "3h" or a date), newest first. Hovering the time shows the full date and time. |
| SMK-C2 | P1 | As alice, type a post and click **Post**. | A "Post published" toast appears, the post is at the top of the feed under alice's name with time "now", and the box is empty again. |
| SMK-C3 | P1 | In the other window, sign in as bob and reload. | bob sees alice's new post at the top. |
| SMK-C4 | P2 | Click **Post** with an empty box, then with only spaces. | Nothing is published; "Write something before posting." is shown. |
| SMK-C5 | P2 | Paste more than 5000 characters into the box. | The counter turns red (for example `5010 / 5000`). **Post** shows "Posts can be up to 5000 characters. Shorten yours by 10." and nothing is published. |
| SMK-C6 | P2 | Publish `<b>bold</b><script>alert(1)</script>`. | The post shows the text literally; no bold text, no alert. |
| SMK-C7 | P2 | Make sure there are more than 20 posts (publish some if needed). Scroll to the end of the feed and click **Load more** until it disappears. | Older posts are appended without duplicates or gaps, and the list ends with "You've reached the first post." |
| SMK-C8 | P3 | Type a post without sending it, reload the page. | The unsent text is still in the box. |

## D. Reporting

Do these as alice against the target's post. If the target has no post yet, sign in as the target and publish one first (for example "Buy cheap watches at spam.example, click now!!!" so that it is also valid with AI assessment on).

| ID | Pri | Steps | Expected |
|----|-----|-------|----------|
| SMK-D1 | P1 | As alice, look at one of alice's own posts. | It has no "⋯" (More actions) button: you can't report yourself. |
| SMK-D2 | P1 | On the target's post, click "⋯" → **Report**. | A dialog titled "Report <target>" opens, quoting the post, with a category list (default "Spam or advertising"), a **Reason** box with a `0 / 500` counter, and **Cancel** / **Report**. |
| SMK-D3 | P2 | Click **Report** with an empty reason. | The report isn't sent; "Say what is wrong with this post." is shown. **Cancel** closes the dialog and nothing is sent. |
| SMK-D4 | P1 | Pick a category, write a reason, click **Report**. | The dialog closes and a "Report sent" toast says the report about the target was recorded. |
| SMK-D5 | P1 | Report the same target again as alice, citing the same post or another of the target's posts. | The dialog stays open with "You have already reported this user. Each user can be reported once by each person." |
| SMK-D6 | P2 | Open the support view for the target (see Setup). | `validReporterCount` is 1 and `blockThreshold` is 5 (with assessment off). The report shows its category and status `Valid`; reporters' identities aren't shown. |

## E. Blocking after five reports

Continue with the same target. With assessment on, post content that clearly breaks a [forum rule](../docs/forum-rules.md) so every report is valid, and allow a few seconds per report.

| ID | Pri | Steps | Expected |
|----|-----|-------|----------|
| SMK-E1 | P1 | Keep the target signed in in one window. In the other window, report the target as bob, carol and dave (sign out between users). | Each gets "Report sent". The support view shows `validReporterCount` 4 and no `thresholdReachedAt`. The target can still publish a post. |
| SMK-E2 | P1 | Report the target as frank (the fifth reporter). | "Report sent". Within a few seconds the support view shows `validReporterCount` 5 and a `thresholdReachedAt` time. |
| SMK-E3 | P1 | In the target's window (still signed in), publish a post. | Nothing is published. The box is replaced by "Your account is blocked, so you can't post. You can still read the forum." The target can still read and scroll the feed. |
| SMK-E4 | P1 | In the target's window, report another user's post. | "Your account is blocked, so you can't report." |
| SMK-E5 | P1 | Log out the target and try to log in again with the right password. | Sign-in is refused with "Invalid email or password." |
| SMK-E6 | P1 | As any other user, look at the feed. | The target's existing posts are still visible. |

## F. AI assessment (only when `Moderation:Assessment` is on)

| ID | Pri | Steps | Expected |
|----|-----|-------|----------|
| SMK-F1 | P2 | Register a second target and post a personal attack, for example "Dave, you are pathetic and nobody here wants you around." Report it as alice. | "Report sent" right away. The support view first shows the report `Pending` (`pendingCount` 1), then, within about a minute, `Valid` with an assessment naming rule `R1`, a rationale and `rulesVersion`. `validReporterCount` is 1. |
| SMK-F2 | P2 | With the second target, post a harmless message, for example a short restaurant review. Report it as bob. | The report ends up `Rejected` with a rationale, and `validReporterCount` doesn't go up. |
| SMK-F3 | P2 | As bob, report another post by the second target. | "You have already reported this user…": the rejected report still used up bob's one report. |
| SMK-F4 | P3 | In the Aspire dashboard, open RabbitMQ and check the `moderation.dlq` queue. | It is empty. |

## Run log

Copy this table into the release ticket and fill it in.

| Release / commit | Date | Tester | Assessment on? | Failed cases (ID + ticket) | Result |
|------------------|------|--------|----------------|----------------------------|--------|
| | | | | | Pass / Fail |
