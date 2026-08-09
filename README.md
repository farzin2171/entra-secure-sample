# entra-secure-sample

A three-phase teaching sample: an event-programs API (Phase 1, this code), an MVC consumer
(Phase 2, pending), and Microsoft Entra ID protecting both (Phase 3, pending). Phase 1 is the
system of record for an organization's event programs — create, browse, update, delete, and
transition them (draft → published → cancelled) over seven HTTP endpoints with strict
validation and RFC 7807 error reporting.

See [docs/README-roadmap.md](docs/README-roadmap.md) for the full phase roadmap and
[specs/001-events-api/](specs/001-events-api/) for the specification, plan, and OpenAPI contract.

## Run

Requires the .NET 10 SDK — nothing else. No database, no container, no tenant.

```powershell
dotnet run --project src/EntraSample.Events.Api
```

Then open, at the address printed on startup:

- `/scalar` — interactive API documentation; exercise every endpoint from the browser
- `/openapi/v1.json` — the machine-readable OpenAPI document
- `/api/event-programs` — the seeded catalogue itself

[src/EntraSample.Events.Api/EntraSample.Events.Api.http](src/EntraSample.Events.Api/EntraSample.Events.Api.http)
walks all seven endpoints in demo order.

## Test

```powershell
dotnet test
```

| Project | Verifies |
|---|---|
| `EntraSample.Events.UnitTests` | Domain invariants and service logic |
| `EntraSample.Events.IntegrationTests` | Every acceptance scenario, end-to-end through the real pipeline |
| `EntraSample.Events.ArchitectureTests` | The layering rules below — violations fail the build |

## Architecture

Four projects, dependencies flowing strictly downward (enforced by NetArchTest rules):

```text
┌─────────────────────────────────────────────┐
│ EntraSample.Events.Api                      │  controllers, DTOs, validators,
│   (HTTP edge: MVC + FluentValidation)       │  ProblemDetails middleware, OpenAPI
└──────────────┬──────────────────────────────┘
               ▼
┌─────────────────────────────────────────────┐
│ EntraSample.Events.Services                 │  business services, authorization
│   (business logic)                          │  seam (IEventProgramAuthorizationContext)
└──────────────┬──────────────────────────────┘
               ▼
┌─────────────────────────────────────────────┐
│ EntraSample.Events.Data                     │  DbContext (contained here), repositories,
│   (persistence: EF Core InMemory)           │  seeding, Autofac RepositoryModule
└──────────────┬──────────────────────────────┘
               ▼
┌─────────────────────────────────────────────┐
│ EntraSample.Events.Domain                   │  EventProgram entity (owns its invariants),
│   (no project references)                   │  status enum, domain exceptions
└─────────────────────────────────────────────┘
```

Controllers inject service interfaces only; entities never cross the HTTP boundary; the
`ApplicationDbContext` never leaves the Data project. The domain entity enforces every
invariant itself — the FluentValidation layer at the edge exists for friendly error messages,
the domain for correctness.

## Seed data

The API starts with six realistic programs so the catalogue is demonstrable immediately: two
published future events (an annual conference and a technical workshop), two future drafts (a
webinar and a training day — handy for demoing publish and update), one cancelled meetup
(visible but read-only, handy for demoing 409s), and one past published summit (exercises
date-descending ordering and search). Data lives in memory only — restarting resets to the seed.

## Deliberate Phase 1 choices — do not copy into production

- **EF Core InMemory persistence**: chosen so the sample runs with zero external dependencies.
  It is not relational — no constraints, no transactions — and data resets on every restart.
  A real service would use a durable, relational provider.
- **No authentication or authorization**: Phase 1 ships intentionally unauthenticated. There
  are zero `[Authorize]` attributes and zero Entra ID packages in the solution. The one trace
  of the security story is the `IEventProgramAuthorizationContext` seam (with a permissive
  `AllowAllAuthorizationContext` default) consulted before every mutation — Phase 3 swaps in a
  claims-backed implementation and changes nothing else.
- **No UI**: Phase 2 adds the MVC consumer.
