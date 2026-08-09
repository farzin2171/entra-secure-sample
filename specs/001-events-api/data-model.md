# Data Model: Event Programs API

**Feature**: `001-events-api` | **Date**: 2026-08-09 | **Source**: [spec.md](spec.md) FR-001..FR-016

## Entity: EventProgram

A scheduled event the organization runs. The single aggregate root of Phase 1.
Extends `BaseEntity<Guid>` (Constitution Article III).

| Field | Type | Constraints | Source |
|---|---|---|---|
| `Id` | `Guid` | Assigned on creation, unique, immutable | FR-002 |
| `Title` | `string` | Required (not blank), ≤ 200 characters | FR-001, FR-016 |
| `Description` | `string` | Optional, ≤ 2000 characters | FR-001, FR-016 |
| `Location` | `string` | Required (not blank), ≤ 200 characters | FR-001, FR-016 |
| `Capacity` | `int` | ≥ 1 and ≤ 100000 | FR-001, FR-016 |
| `StartsAt` | `DateTimeOffset` | Must not be in the past at creation time | FR-001, FR-015 |
| `EndsAt` | `DateTimeOffset` | Must be strictly after `StartsAt` | FR-001, FR-014 |
| `Status` | `EventProgramStatus` | `Draft` on creation; transitions per state machine below | FR-003, FR-010..FR-012 |
| `CreatedAt` | `DateTimeOffset` | Set on creation, immutable | FR-004 |
| `UpdatedAt` | `DateTimeOffset` | Advances on every successful mutation | FR-004 |

All setters are private. State changes only through the factory and behavior methods:

| Member | Behavior | Errors |
|---|---|---|
| `static Create(title, description, location, capacity, startsAt, endsAt)` | Validates every constraint above, returns a `Draft` program with `CreatedAt = UpdatedAt = now` | `DomainException` naming the offending field(s) |
| `UpdateDetails(title, description, location, capacity, startsAt, endsAt)` | Re-validates field constraints, advances `UpdatedAt` | `ConflictException` if `Status == Cancelled`; `DomainException` on invalid fields |
| `Publish()` | `Draft → Published`, advances `UpdatedAt` | `ConflictException` if not `Draft` |
| `Cancel()` | `Draft or Published → Cancelled`, advances `UpdatedAt` | `ConflictException` if already `Cancelled` |

**Update note**: `StartsAt` in the past is rejected only *at creation* (FR-015). Updates
re-validate date ordering (FR-014) and field shapes but do not reject a past `StartsAt`,
so an in-flight program's other details remain editable after it has started.

## Enum: EventProgramStatus

| Value | Meaning | Permitted operations |
|---|---|---|
| `Draft` | Details still being worked out | UpdateDetails, Publish, Cancel, Delete |
| `Published` | Details locked in, publicly confirmed | UpdateDetails, Cancel, Delete |
| `Cancelled` | Withdrawn; remains visible as a record | Delete only (read-only otherwise) |

### State machine

```text
            Publish()
   Draft ──────────────▶ Published
     │                       │
     │       Cancel()        │  Cancel()
     └──────────▶ Cancelled ◀┘

  Any other transition → ConflictException (HTTP 409)   [FR-012]
  Delete is permitted from every state and is permanent  [FR-013, hard delete]
```

## Query model

Catalogue reads (FR-005..FR-007) are served through the repository with specification-based
filtering (Constitution Article III — no `IQueryable` across layer boundaries):

| Parameter | Type | Semantics |
|---|---|---|
| `status` | `EventProgramStatus?` | Exact match; unrecognised value → 400 listing valid values |
| `search` | `string?` | Case-insensitive substring match on `Title` OR `Location` |
| `page` | `int` | 1-based, default 1 |
| `pageSize` | `int` | Default 20, max 100 |

Ordering: `StartsAt` descending (FR-005). A page beyond the last returns an empty item list,
not an error.

## Relationships

None in Phase 1. `EventProgram` is the only entity; attendees, registrations, and sessions are
explicitly out of scope.

## Seed data (FR-018)

Six programs seeded at startup by `EventProgramSeeder` (Data layer, Constitution Article II):

| # | Kind | Status | Dates | Purpose in demo |
|---|---|---|---|---|
| 1 | Annual conference | Published | Future | Headline item, first in default ordering |
| 2 | Technical workshop | Published | Future | Second published future item for list realism |
| 3 | Webinar | Draft | Future | Exercises Publish in a demo |
| 4 | Training day | Draft | Future | Exercises UpdateDetails + validation in a demo |
| 5 | Meetup | Cancelled | Future | Shows cancelled items stay visible; exercises 409s |
| 6 | Past summit | Published | Past | Exercises date-descending ordering and search |

Titles/locations vary enough that `search` filtering is visibly demonstrable.
