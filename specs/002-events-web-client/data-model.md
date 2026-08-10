# Data Model: Event Programs Web Client

**Feature**: `002-events-web-client` | **Date**: 2026-08-10
**Input**: [spec.md](spec.md), [research.md](research.md), Phase 1 contracts

The web application owns no persistent data (spec: out of scope). Its "data model" is three
layers of transient shapes: the **shared wire contracts** (extracted from Phase 1), the
**client result types** that classify API outcomes, and the **view models** the pages render.
Domain entities never appear anywhere in this feature — the domain stays server-side
(constitution Article I addendum).

## 1. Shared wire contracts — `EntraSample.Events.Contracts` (extracted)

Moved from `EntraSample.Events.Api/Contracts` with two deliberate changes; field shapes are
otherwise identical to Phase 1 so the wire format does not change.

### Extraction changes

1. **`EventProgramStatusDto`** (new enum: `Draft`, `Published`, `Cancelled`, serialized
   `draft` / `published` / `cancelled` exactly as Phase 1 serializes `EventProgramStatus`).
   The current `EventProgramResponse` exposes the Domain enum directly; Contracts must not
   reference Domain, so the response record switches to the DTO enum. JSON on the wire is
   byte-identical.
2. **`EventProgramResponse.FromDomain(EventProgram)` moves out** of the record into a mapper in
   the Api project (e.g. `Api/Mapping/EventProgramResponseMapper.cs`), because Contracts cannot
   reference `EntraSample.Events.Domain`.

### Types (fields unchanged from Phase 1)

| Type | Fields | Notes |
|---|---|---|
| `CreateEventProgramRequest` | `Title` (string, ≤200), `Description` (string?, ≤2000), `Location` (string, ≤200), `Capacity` (int, 1–100000), `StartsAt`, `EndsAt` (DateTimeOffset) | validation authority remains the API |
| `UpdateEventProgramRequest` | same editable fields as create | full replacement (PUT) |
| `ListEventProgramsRequest` | `Status` (string?), `Search` (string?), `Page` (int, default 1), `PageSize` (int, default 20, cap 100) | status as text so bad values yield a helpful 400 |
| `EventProgramResponse` | `Id` (Guid), `Title`, `Description`, `Location`, `Capacity`, `StartsAt`, `EndsAt`, `Status` (**`EventProgramStatusDto`**), `CreatedAt`, `UpdatedAt` | |
| `PagedResponse<T>` | `Items` (IReadOnlyList<T>), `Page`, `PageSize`, `TotalCount`, `TotalPages` | beyond-last-page → empty `Items` |
| `EventProgramStatusDto` | `Draft` \| `Published` \| `Cancelled` | new; wire twin of the domain enum |

## 2. Client result types — `EntraSample.Events.Client`

### `ApiResult` / `ApiResult<T>`

A closed, discriminated outcome. Exactly one of the following states; controllers switch
exhaustively (research R6).

| State | Produced by | Payload |
|---|---|---|
| `Success` | 200 / 201 / 204 | `Value` (on `ApiResult<T>`) |
| `ValidationFailure` | 400 `ValidationProblemDetails` | `Errors: IDictionary<string, string[]>` keyed by DTO property name |
| `NotFound` | 404 | — |
| `Conflict` | 409 `ProblemDetails` | `Message: string` (the problem `detail`, human-readable — feeds FR-113) |
| `Forbidden` | 403 | — (unreachable until Phase 3; arm exists now) |
| `Unavailable` | network failure, timeout, 5xx, unparseable body | — (detail is logged in the client, never surfaced — FR-116) |

Invariants:

- No `HttpResponseMessage`, status code, or raw body crosses the `IEventProgramApiClient`
  boundary.
- `Errors` keys are DTO property names; the web layer copies them into `ModelState` — so DTO
  and form view-model property names must match, or be explicitly mapped and unit-tested.

## 3. Web view models — `EntraSample.Events.Web/Models`

### `CatalogueQuery`

The coordinator's current view of the catalogue (spec Key Entity). Bound from the query string
and re-emitted into every pager/filter/search link, so the address bar is the single source of
truth (FR-105).

| Field | Type | Default | Rule |
|---|---|---|---|
| `Status` | `EventProgramStatusDto?` | null (all) | invalid text → treated as null, not an error page |
| `Search` | `string?` | null | trimmed; empty → null |
| `Page` | `int` | 1 | < 1 → 1; beyond last page → API returns empty page (spec edge case) |
| `PageSize` | `int` | 20 (API default) | no UI control (clarification); values from shared URLs passed through, API caps at 100 |

Round-trip rule: `CatalogueQuery` → query string → `CatalogueQuery` is lossless (unit-tested).
Maps 1:1 onto `ListEventProgramsRequest`.

### `EventProgramListViewModel`

| Field | Type | Source |
|---|---|---|
| `Items` | `IReadOnlyList<EventProgramResponse>` | API page |
| `Query` | `CatalogueQuery` | current request |
| `Page`, `PageSize`, `TotalCount`, `TotalPages` | int | `PagedResponse` metadata |
| `IsFiltered` | bool (derived) | `Status != null \|\| Search != null` — distinguishes "no programs at all" from "filter matched nothing" (spec edge case) |

### `EventProgramDetailsViewModel`

| Field | Type | Notes |
|---|---|---|
| `Program` | `EventProgramResponse` | as returned |
| `CanEdit` | bool (derived) | status is Draft or Published **and** `IUserPermissions.CanEdit` |
| `CanPublish` | bool (derived) | status is Draft **and** `IUserPermissions.CanPublish` |
| `CanCancel` | bool (derived) | status is Published **and** `IUserPermissions.CanPublish` |
| `CanDelete` | bool (derived) | any status **and** `IUserPermissions.CanDelete` |

Status/permission clauses stay separate (research R8). Action legality (FR-109):

| Status | Edit | Publish | Cancel | Delete |
|---|---|---|---|---|
| Draft | ✓ | ✓ | — | ✓ |
| Published | ✓ | — | ✓ | ✓ |
| Cancelled | — | — | — | ✓ |

### `EventProgramFormViewModel`

Shared by Create and Edit. Property names deliberately match the request DTOs so
`ValidationProblemDetails.errors` copies into `ModelState` without translation (research R6).

| Field | Type | Data annotations (client-side hint only — FR-111) |
|---|---|---|
| `Title` | `string` | `[Required]`, `[StringLength(200)]` |
| `Description` | `string?` | `[StringLength(2000)]` |
| `Location` | `string` | `[Required]`, `[StringLength(200)]` |
| `Capacity` | `int` | `[Range(1, 100000)]` |
| `StartsAt` | `DateTimeOffset` | `[Required]` |
| `EndsAt` | `DateTimeOffset` | `[Required]` (start-before-end is the API's call; rendered against the date fields on 400 — FR-112) |

### Flash messages (`_Alerts`)

One-shot success/warning messages carried across the POST-redirect-GET boundary in `TempData`
(FR-114): `Success: string?`, `Warning: string?`. Rendered once, then gone. No error detail ever
travels this channel (FR-116) — errors render as pages or `ModelState` entries.

## 4. State transitions (rendered, not owned)

The web app renders — but never enforces — the lifecycle owned by the Phase 1 domain:

```
Draft ──publish──▶ Published ──cancel──▶ Cancelled
  │                    │                     │
  └───────delete───────┴────────delete──────┘
```

A transition the UI offered but the API refused (someone else got there first) arrives as
`Conflict` and renders as a plain-language message on the details page (FR-113, scenario 12).
The UI's action gating is a courtesy; the API is the referee.
