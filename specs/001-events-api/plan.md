# Implementation Plan: Event Programs API

**Branch**: `001-events-api` | **Date**: 2026-08-09 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/001-events-api/spec.md`

## Summary

Build the system of record for an organization's event programs: an HTTP API that creates,
browses, updates, deletes, and transitions (draft → published → cancelled) event programs, with
strict validation and RFC 7807 error reporting. Technically: an ASP.NET Core (.NET 10) MVC
controller API over a four-layer architecture (Api → Services → Data → Domain), EF Core InMemory
persistence seeded at startup, Autofac module registration, FluentValidation at the edge with a
rich domain model enforcing invariants, and OpenAPI + Scalar for interactive documentation.
Phase 1 of 3 — it ships unauthenticated by design, with a named authorization seam
(`IEventProgramAuthorizationContext`) so Phase 3's Entra ID integration is a small, readable diff.

## Technical Context

**Language/Version**: C# / .NET 10 (ASP.NET Core)
**Primary Dependencies**: ASP.NET Core MVC (`[ApiController]`), EF Core 10 (InMemory provider), Autofac, FluentValidation, built-in OpenAPI document + Scalar UI
**Storage**: EF Core `Microsoft.EntityFrameworkCore.InMemory` — in-memory by design (Constitution Article IX); data resets on restart, reseeded at startup
**Testing**: xUnit + FluentAssertions; `WebApplicationFactory` for integration tests; NetArchTest for architecture rules
**Target Platform**: Cross-platform ASP.NET Core web service (`dotnet run`, no external dependencies)
**Project Type**: Web service (API only — front end is Phase 2)
**Performance Goals**: Catalogue and single-program requests under 1 second at 1,000 programs (SC-004); trivially met by InMemory storage
**Constraints**: Zero external dependencies (no database, container, or tenant); no authentication in this phase; no design decision may force Phase 3 to reshape the service layer (Article VIII)
**Scale/Scope**: Teaching sample — 1 entity, 7 endpoints, 3 statuses, ~1,000 programs max; clarity outweighs cleverness

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Article | Gate | Compliance |
|---|---|---|
| I — Four-layer architecture | Dependencies flow downward only | PASS — four projects: `Api → Services → Data (interfaces) / Domain`, references wired one direction only |
| II — DbContext containment | `ApplicationDbContext` only in `.Data` | PASS — context, configurations, and `EventProgramSeeder` all live in `.Data`; `Program.cs` triggers seeding through the Data layer, never touches the context |
| III — Repository pattern | Entities persist via `IDatabaseRepository<T, K>` | PASS — `IEventProgramRepository : IDatabaseRepository<EventProgram, Guid>`; `EventProgram : BaseEntity<Guid>`; filtering via specifications, no `IQueryable` across boundaries |
| IV — Service layer ownership | Controllers inject service interfaces only | PASS — `EventProgramsController` injects `IEventProgramService` only |
| V — Registration discipline | `RepositoryModule` / `ServiceModule` | PASS — Autofac modules; no inline domain registrations in `Program.cs` |
| VI — Verifiable architecture | Architecture test suite gates the build | PASS — `EntraSample.Events.ArchitectureTests` with NetArchTest rules for all four Article VI checks |
| VII — Contract-first API | DTOs, RFC 7807, precise status codes, OpenAPI | PASS — DTOs in `.Api/Contracts`; ProblemDetails middleware; 201+Location / 204 / 400 / 404 / 409 mapping; OpenAPI + Scalar |
| VIII — Security seam | Named seam, permissive default, no secrets | PASS — `IEventProgramAuthorizationContext` + `AllowAllAuthorizationContext`; consulted before every mutation; no secrets exist in Phase 1 |
| IX — Demonstrability | `dotnet run`, zero deps, seeded, XML docs | PASS — InMemory + startup seeding (6 programs); XML doc comments on every public type |
| X — Conventions | Branch/commit conventions, artifacts committed first | PASS — feature branch `001-events-api`; spec/plan/tasks committed before implementation |

**Initial check: PASS (no violations). Post-design re-check: PASS — the Phase 1 design artifacts introduce nothing outside these gates.**

## Project Structure

### Documentation (this feature)

```text
specs/001-events-api/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   └── event-programs-api.yaml
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
src/
├── EntraSample.Events.Domain/
│   ├── Common/BaseEntity.cs
│   ├── Common/ISpecification.cs
│   ├── Entities/EventProgram.cs
│   ├── Enums/EventProgramStatus.cs
│   └── Exceptions/{DomainException,NotFoundException,ConflictException,ForbiddenException}.cs
├── EntraSample.Events.Data/
│   ├── ApplicationDbContext.cs
│   ├── Configurations/EventProgramConfiguration.cs
│   ├── Repositories/Interfaces/{IDatabaseRepository.cs,IEventProgramRepository.cs}
│   ├── Repositories/Database/{BaseRepository.cs,EventProgramRepository.cs}
│   ├── Seeding/EventProgramSeeder.cs
│   └── Modules/RepositoryModule.cs
├── EntraSample.Events.Services/
│   ├── Interfaces/IEventProgramService.cs
│   ├── EventProgramService.cs
│   ├── Authorization/{IEventProgramAuthorizationContext.cs,AllowAllAuthorizationContext.cs}
│   └── Modules/ServiceModule.cs
└── EntraSample.Events.Api/
    ├── Program.cs
    ├── Controllers/EventProgramsController.cs
    ├── Contracts/{CreateEventProgramRequest,UpdateEventProgramRequest,
    │              EventProgramResponse,PagedResponse}.cs
    ├── Validation/{CreateEventProgramRequestValidator,UpdateEventProgramRequestValidator}.cs
    └── Middleware/ProblemDetailsExceptionMiddleware.cs

tests/
├── EntraSample.Events.UnitTests/           # Domain invariants + service logic
├── EntraSample.Events.IntegrationTests/    # WebApplicationFactory, every acceptance scenario
└── EntraSample.Events.ArchitectureTests/   # NetArchTest rules (Article VI)
```

**Structure Decision**: Single web-service solution with the four constitution-mandated source
projects under `src/` and three test projects under `tests/`. There is no frontend directory —
the web front end is Phase 2 and will be a separate feature. Namespaces mirror folders
one-to-one so a reader can follow Controller → Service → Repository → DbContext in one pass
(Article IX).

## Design Highlights

### Domain model owns its invariants

`EventProgram` uses private setters, a static `Create(...)` factory enforcing FR-014..FR-016,
and behavior methods (`UpdateDetails`, `Publish`, `Cancel`) that throw `ConflictException` on
illegal transitions. Invariants live in the domain rather than the service — the single most
instructive choice in the sample. Full field/state detail in [data-model.md](data-model.md).

### API surface

Seven endpoints under `/api/event-programs`; lifecycle transitions are separate `POST`
sub-resources (`/publish`, `/cancel`) rather than a `PATCH` on `status`, because Phase 3 gates
*editing* and *publishing* on different Entra ID scopes — modelling them as distinct operations
now means Phase 3 adds authorization attributes and changes nothing else. Full contract in
[contracts/event-programs-api.yaml](contracts/event-programs-api.yaml).

### The Phase 3 seam

```csharp
// EntraSample.Events.Services.Authorization
public interface IEventProgramAuthorizationContext
{
    bool CanEdit { get; }
    bool CanPublish { get; }
    bool CanDelete { get; }
    string? CurrentUserId { get; }
}
```

`AllowAllAuthorizationContext` returns `true` and a null user id in Phase 1.
`EventProgramService` consults it before every mutation and throws `ForbiddenException` when
denied. Phase 3 swaps in a claims-backed implementation registered in `ServiceModule`; the
service, controller, and repository are untouched. This is the one piece of "unused" code
Phase 1 carries deliberately — it is what makes the Phase 3 diff small enough to read in a demo.

### Error mapping (Article VII)

| Exception | Status | ProblemDetails `type` |
|---|---|---|
| `ValidationException` (FluentValidation) | 400 | `.../validation-error` |
| `NotFoundException` | 404 | `.../not-found` |
| `ConflictException` | 409 | `.../state-conflict` |
| `ForbiddenException` | 403 | `.../forbidden` (unreachable in Phase 1, wired for Phase 3) |
| unhandled | 500 | `.../internal-error`, no detail leaked |

### Seed data

Six programs spanning all three statuses and a mix of past and future dates, so Phase 2's list
view has something worth rendering and filters are visibly exercised (FR-018, SC-006).

## Risks

- **InMemory provider is not relational.** It will not catch constraint or transaction bugs.
  Acceptable for a sample; called out in the README so nobody copies the choice into production.
- **Seeded data resets on restart.** Intentional (spec: durable storage is out of scope);
  documented in the README.

## Phase Gate

Phase 1 is done when `dotnet test` passes all three test projects, `dotnet run` serves the
Scalar UI, and every acceptance scenario in [spec.md](spec.md) has a passing integration test.

## Complexity Tracking

*No constitution violations — table intentionally empty.*
