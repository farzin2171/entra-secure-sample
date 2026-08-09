# Implementation Plan: Event Programs API

**Feature**: `001-events-api` | **Spec**: `spec.md` | **Constitution**: v1.0.0

## Technical context

| Decision | Choice | Rationale |
|---|---|---|
| Runtime | .NET 10 | Matches the team's existing Equisoft.Apply stack |
| API style | ASP.NET Core MVC controllers (`[ApiController]`) | Mirrors the target codebase; Minimal APIs would not exercise the layering the sample teaches |
| Persistence | EF Core 10 + `Microsoft.EntityFrameworkCore.InMemory` | Constitution Article IX — zero external dependencies |
| DI container | Autofac modules | Matches Article V and existing `RepositoryModule` / `ServiceModule` convention |
| Validation | FluentValidation on request DTOs + domain guard clauses in the entity | Field-shape rules at the edge, invariants in the domain |
| Errors | RFC 7807 via `ProblemDetails` + a global exception-mapping middleware | Article VII |
| API docs | Built-in OpenAPI document + Scalar UI | Swashbuckle is no longer the .NET default |
| Testing | xUnit + FluentAssertions; `WebApplicationFactory` for integration; NetArchTest for architecture | Article VI |

### Constitution check

| Article | Compliance |
|---|---|
| I — Four layers | Four projects, references wired one direction only |
| II — DbContext containment | `ApplicationDbContext` lives in `.Data`; seeding via `EventProgramSeeder` in `.Data` |
| III — Repository pattern | `IEventProgramRepository : IDatabaseRepository<EventProgram, Guid>` |
| IV — Service ownership | `EventProgramsController` injects `IEventProgramService` only |
| V — Registration | `RepositoryModule` / `ServiceModule` |
| VI — Verifiable | `ArchitectureTests` project with NetArchTest rules |
| VII — Contract-first | DTOs in `.Api/Contracts`, mapping in `.Services` |
| VIII — Security seam | `IEventProgramAuthorizationContext` with `AllowAllAuthorizationContext` default |
| IX — Demonstrable | InMemory + seeded + `dotnet run` |
| X — Conventions | branch `feature/001-events-api` |

**No violations. No complexity deviations to record.**

## Project structure

```
src/
├── EntraSample.Events.Domain/
│   ├── Common/BaseEntity.cs
│   ├── Common/ISpecification.cs
│   ├── Entities/EventProgram.cs
│   ├── Enums/EventProgramStatus.cs
│   └── Exceptions/{DomainException,NotFoundException,ConflictException}.cs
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
├── EntraSample.Events.UnitTests/
├── EntraSample.Events.IntegrationTests/
└── EntraSample.Events.ArchitectureTests/
```

## Domain model

```csharp
public class EventProgram : BaseEntity<Guid>
{
    public string Title { get; private set; }
    public string Description { get; private set; }
    public string Location { get; private set; }
    public int Capacity { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public EventProgramStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static EventProgram Create(...);   // enforces FR-014..FR-016
    public void UpdateDetails(...);           // throws ConflictException if cancelled
    public void Publish();                    // draft → published, else ConflictException
    public void Cancel();                     // draft|published → cancelled
}
```

Private setters and static factory keep invariants inside the domain rather than in the service —
this is the single most instructive choice in the sample, so it stays even though anaemic models
would be shorter.

## API surface

| Method | Route | Success | Failures |
|---|---|---|---|
| `GET` | `/api/event-programs?status=&search=&page=1&pageSize=20` | `200` paged | `400` bad status |
| `GET` | `/api/event-programs/{id}` | `200` | `404` |
| `POST` | `/api/event-programs` | `201` + `Location` | `400` |
| `PUT` | `/api/event-programs/{id}` | `204` | `400`, `404`, `409` |
| `POST` | `/api/event-programs/{id}/publish` | `204` | `404`, `409` |
| `POST` | `/api/event-programs/{id}/cancel` | `204` | `404`, `409` |
| `DELETE` | `/api/event-programs/{id}` | `204` | `404` |

Status transitions are separate endpoints rather than a `PATCH` on `status`, because Phase 3 will
gate *editing* and *publishing* on different Entra ID scopes. Modelling them as distinct resources
now means Phase 3 adds attributes and changes nothing else.

## The Phase 3 seam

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
service, controller, and repository are untouched.

This is the one piece of "unused" code Phase 1 carries deliberately — it is what makes the Phase 3
diff small enough to read in a demo.

## Error mapping

| Exception | Status | `type` |
|---|---|---|
| `ValidationException` (FluentValidation) | 400 | `.../validation-error` |
| `NotFoundException` | 404 | `.../not-found` |
| `ConflictException` | 409 | `.../state-conflict` |
| `ForbiddenException` | 403 | `.../forbidden` |
| unhandled | 500 | `.../internal-error`, no detail leaked |

## Seed data

Six programs spanning all three statuses and a mix of past and future dates, so Phase 2's list
view has something worth rendering and filters are visibly exercised.

## Risks

- **InMemory provider is not relational.** It will not catch constraint or transaction bugs. This
  is acceptable for a sample but should be called out in the README so nobody copies the choice
  into production.
- **Seeded data resets on restart.** Intentional; documented in the README.

## Phase gate

Phase 1 is done when `dotnet test` passes all three test projects, `dotnet run` serves the Scalar
UI, and every acceptance scenario in `spec.md` has a passing integration test.
