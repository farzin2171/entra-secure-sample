# Quickstart: Event Programs API

**Feature**: `001-events-api` — Phase 1 runs with zero external dependencies: no database, no
container, no tenant (Constitution Article IX).

## Prerequisites

- .NET 10 SDK

## Run

```powershell
dotnet run --project src/EntraSample.Events.Api
```

The API starts with six realistic sample programs already seeded. Open the interactive
documentation (Scalar UI) at the address printed on startup, e.g.:

- `https://localhost:<port>/scalar` — interactive documentation, exercise every endpoint
- `https://localhost:<port>/openapi/v1.json` — machine-readable OpenAPI document

Data lives in memory only: restarting the app resets the catalogue to the seed data.

## Try it

Browse the seeded catalogue:

```powershell
curl https://localhost:<port>/api/event-programs
```

Create a program (recorded as a draft, returns `201` with a `Location` header):

```powershell
curl -X POST https://localhost:<port>/api/event-programs `
  -H "Content-Type: application/json" `
  -d '{
    "title": "Architecture Deep Dive",
    "description": "A hands-on walkthrough of the four-layer sample.",
    "location": "Montreal HQ, Room 4B",
    "capacity": 40,
    "startsAt": "2026-10-01T13:00:00-04:00",
    "endsAt": "2026-10-01T17:00:00-04:00"
  }'
```

Publish it, then cancel it (lifecycle transitions are dedicated endpoints):

```powershell
curl -X POST https://localhost:<port>/api/event-programs/{id}/publish   # 204
curl -X POST https://localhost:<port>/api/event-programs/{id}/cancel    # 204
curl -X POST https://localhost:<port>/api/event-programs/{id}/publish   # 409 state conflict
```

Filter and search the catalogue:

```powershell
curl "https://localhost:<port>/api/event-programs?status=published&search=workshop&page=1&pageSize=10"
```

Every failure returns an RFC 7807 problem document; validation failures name the failing
fields in `errors`.

## Test

```powershell
dotnet test
```

Runs all three suites:

| Project | Verifies |
|---|---|
| `EntraSample.Events.UnitTests` | Domain invariants and service logic |
| `EntraSample.Events.IntegrationTests` | Every acceptance scenario in [spec.md](spec.md), end-to-end through the real pipeline |
| `EntraSample.Events.ArchitectureTests` | The constitution's layering rules (Article VI) — these fail the build on violations |

## Phase gate

Phase 1 is complete when `dotnet test` passes all three projects, `dotnet run` serves the
Scalar UI, and every acceptance scenario has a passing integration test.

## What is deliberately absent

- **Authentication/authorization** — Phase 3 adds Entra ID. The only trace in Phase 1 is the
  permissive `IEventProgramAuthorizationContext` seam.
- **A user interface** — Phase 2.
- **Durable storage** — EF Core InMemory by design; do not copy this choice into production.
