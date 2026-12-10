# UI design

Static mockups of the Angular client, one folder per feature. Each page opens straight from disk: plain HTML and CSS, no build. The styling imitates PrimeNG's Aura preset (the theme `forum-client` uses), and class names name the PrimeNG component each element becomes.

| Feature | Mockup | Design notes |
|---------|--------|--------------|
| Feed: list and create posts | [feed/index.html](feed/index.html) | [plans/2026-12-09-feed-ui-and-bff-posts-route.md](../plans/2026-12-09-feed-ui-and-bff-posts-route.md) |
| Account: my account, standing, reports I submitted and about me | [account/index.html](account/index.html) | [plans/2026-12-10-account-page.md](../plans/2026-12-10-account-page.md) |

Every mockup has a light and a dark theme (Aura's light and dark palettes). The moon/sun button switches them; dark is the `app-dark` class on `<html>`, the same selector the client gives PrimeNG, and the first visit follows the system setting.

Mockups show every state a screen can be in (loading, empty, error, blocked …), not only the happy path. They are a reference for the implementation, not a pixel spec: where they disagree with PrimeNG's defaults, PrimeNG wins.
