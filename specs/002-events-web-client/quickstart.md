# Quickstart: Event Programs Web Client

**Feature**: `002-events-web-client` | **Date**: 2026-08-10

## Prerequisites

- .NET 10 SDK
- Nothing else. No database, no container, no tenant, no Node.js (constitution Article IX).
  The Playwright UI tests are opt-in and download a browser — see the last section.

## Run it

### Option A — multi-project launch profile (preferred)

```bash
dotnet run --project src/EntraSample.Events.Api      # terminal 1 → https://localhost:7001
dotnet run --project src/EntraSample.Events.Web      # terminal 2 → https://localhost:7002
```

(Or start both from the IDE's compound/multi-project launch profile.)

Open **https://localhost:7002**. The catalogue shows the six seeded programs from the API.

The web app finds the API through configuration, never a compiled-in constant (FR-118):

```jsonc
// src/EntraSample.Events.Web/appsettings.Development.json
{
  "EventsApi": { "BaseUrl": "https://localhost:7001" }
}
```

> **Note**: the API's data is in-memory. Restarting the API resets it to the six seeded
> programs — expected, inherited from Phase 1.

## A five-minute tour (the twelve scenarios)

1. **Catalogue** — home page lists programs with title, dates, location, capacity, status
   badge, most recently starting first.
2. **Paging** — create enough programs to overflow a page (page size is 20) or append
   `?pageSize=3` to the address; move between pages, position shown.
3. **Filter** — pick a status; only matching programs listed, filter visibly applied.
4. **Search** — type a term; matches on title or location only.
5. **Shareable views** — copy the address with filter + search + page applied, open it in a
   private window: same view (FR-105).
6. **Details** — open a program: full details, and only the actions legal for its status.
7. **Create** — valid details → back on the catalogue with a success message naming it.
8. **Validation** — end date before start date → form redisplayed, input preserved, message on
   the date fields (from the API, not the browser).
9. **Edit** — change a draft's venue, save → change visible, confirmation shown.
10. **Publish** — publish a draft → badge flips to published.
11. **Cancel** — cancel a published program → confirmation page first (irreversible), then
    badge flips, edit disappears.
12. **Conflict** — in a second tab cancel a program, then publish it from the first tab → a
    plain-language message explains the action is no longer possible for its current status.

Also worth seeing: stop the API and refresh — a service-unavailable page with a retry link,
no stack trace (FR-115/116). Open `/event-programs/00000000-0000-0000-0000-000000000000` — a
not-found page with a way back. Disable JavaScript and repeat 7–11 — everything still works
(FR-121).

## Test it

```bash
dotnet test                                   # unit + integration + architecture tests
```

- `EntraSample.Events.Web.UnitTests` — ApiResult mapping, CatalogueQuery round-tripping,
  ModelState copying, controller outcomes via WebApplicationFactory + stubbed API handler.
- `EntraSample.Events.ArchitectureTests` — now also asserts: `Web` references no server
  assembly; `Contracts` references nothing; no EF Core in the web slice.
- Phase 1's test projects must remain green — the Contracts extraction is verified by them.

### UI tests (opt-in — downloads a browser)

```bash
dotnet build tests/EntraSample.Events.Web.UiTests
pwsh tests/EntraSample.Events.Web.UiTests/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test tests/EntraSample.Events.Web.UiTests
```

Runs the twelve acceptance scenarios in a real browser (JavaScript disabled for the core-flow
runs). Excluded from the plain `dotnet test` sweep so the default setup stays dependency-free.

## What's deliberately absent (Phase 3 checklist)

- Zero Entra ID packages, zero `[Authorize]` attributes, zero token code.
- `ApiTokenHandler` exists and does nothing — Phase 3 puts token acquisition there.
- `IUserPermissions` / `AllowAllUserPermissions` — Phase 3 swaps in a claims-backed
  implementation; views already consult it.
- `_UserNav` shows "Not signed in" — Phase 3 turns it into the sign-in/sign-out control.
