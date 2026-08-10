# Contract: Web Routes — Event Programs Web Client

**Feature**: `002-events-web-client` | **Date**: 2026-08-10

The application's outward interface is its pages. Every route below works with JavaScript
disabled (FR-121); every POST carries an anti-forgery token (FR-117) and follows
POST-redirect-GET on success (FR-114, research R7).

## Catalogue

### `GET /` and `GET /event-programs`

Query string: `status` (draft|published|cancelled, optional), `search` (optional), `page`
(default 1), `pageSize` (default 20 — no UI control, honoured from shared URLs).

| Condition | Response |
|---|---|
| API returns a page | 200 — catalogue with title, dates, location, capacity, status badge per program; pager showing position; applied filter/search visible (FR-101–FR-105) |
| Page beyond last | 200 — empty-state with paging controls still usable (edge case) |
| No programs at all | 200 — empty state inviting creation of the first program |
| Filter/search matched nothing | 200 — "matched nothing" state with a clear-filter link |
| API unreachable | 200/503 — service-unavailable page with retry link (FR-115) |

The address bar fully encodes the view — copying the URL reproduces filter, search, and page
(FR-105, acceptance scenario US1-5).

## Details

### `GET /event-programs/{id}`

| Condition | Response |
|---|---|
| Program exists | 200 — full details + only the actions legal for its status (FR-106, FR-109; legality table in data-model.md §3) |
| Unknown id | 404 — not-found page with link back to the catalogue (FR-115) |
| API unreachable | service-unavailable page |

## Create

### `GET /event-programs/create` → 200, empty form
### `POST /event-programs/create`

| API outcome | Response |
|---|---|
| 201 Created | 303 → catalogue with success flash naming the program (scenario US3-1) |
| 400 validation | 200 — form redisplayed, messages attached to the offending fields, input preserved (FR-112, scenario US3-2) |
| unavailable | service-unavailable page (form input is lost only on this path; acceptable, documented) |

## Edit

### `GET /event-programs/{id}/edit`

Offered only for Draft/Published (FR-108). Cancelled → the edit route itself returns the
details redirect with a warning, not a form.

### `POST /event-programs/{id}/edit`

| API outcome | Response |
|---|---|
| 204 | 303 → catalogue with success flash (scenario US4-1) |
| 400 validation | form redisplayed, field-anchored errors, input preserved |
| 404 | not-found page |
| 409 conflict (e.g. cancelled meanwhile) | 303 → details with plain-language warning naming the current status (FR-113) |

## Lifecycle actions

Publish is a direct POST from the details page. Cancel and delete get dedicated GET
confirmation pages because they are irreversible (FR-110) and must work without JavaScript
(FR-121).

### `POST /event-programs/{id}/publish`

| API outcome | Response |
|---|---|
| 204 | 303 → details (or catalogue) with success flash; badge now Published (scenario US5-1) |
| 409 | 303 → details with readable warning naming current status (scenario US5-4) |
| 404 | not-found page |

### `GET /event-programs/{id}/cancel` → 200, confirmation page stating the action cannot be undone
### `POST /event-programs/{id}/cancel`

| API outcome | Response |
|---|---|
| 204 | 303 → details with success flash; badge Cancelled; edit no longer offered (scenario US5-2) |
| 409 / 404 | as publish |

### `GET /event-programs/{id}/delete` → 200, confirmation page
### `POST /event-programs/{id}/delete`

| API outcome | Response |
|---|---|
| 204 | 303 → catalogue with success flash confirming removal (scenario US5-3) |
| 404 | 303 → catalogue with warning (already gone — treat as done) |

## Error surfaces (shared)

| Page | Trigger | Requirement |
|---|---|---|
| `NotFound` | 404 from API on a specific program | FR-115 — link back to catalogue |
| `ServiceUnavailable` | `ApiResult.Unavailable` (network/timeout/5xx) | FR-115 — retry link; no stack trace, detail logged only (FR-116) |
| `Error` | unhandled exception in the web app itself | generic; no detail (FR-116) |
| `AccessDenied` | `ApiResult.Forbidden` | present, unreachable until Phase 3 |

## Cross-cutting guarantees

- **Anti-forgery**: every POST validates a token; a stale/duplicate submission is rejected as an
  invalid request, not silently re-executed (FR-117, edge case "form submitted twice").
- **Flash messages**: every successful state change lands on a page showing a one-shot
  confirmation (FR-114).
- **Navigation**: `_UserNav` region present on every page showing the unauthenticated
  placeholder (FR-120).
- **Responsive**: all routes usable at ~768px and ~375px widths (FR-119).
