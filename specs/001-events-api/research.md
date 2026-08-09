# Research: Event Programs API

**Feature**: `001-events-api` | **Date**: 2026-08-09

All technical choices were pre-resolved in the project's draft planning documents
(`docs/plan.md`) and validated against the constitution (v1.0.0). No NEEDS CLARIFICATION
markers remained in the Technical Context. Each decision is recorded below with its rationale
and the alternatives considered.

## R-001: Runtime — .NET 10 / C#

- **Decision**: .NET 10 with ASP.NET Core.
- **Rationale**: Matches the team's existing Equisoft.Apply stack, so the sample teaches
  patterns readers will apply directly in their day job. Current LTS-track release with
  built-in OpenAPI document generation.
- **Alternatives considered**: .NET 8 (older LTS — no advantage for a fresh teaching sample);
  Node/Express (would not exercise the layering conventions the sample exists to teach).

## R-002: API style — MVC controllers with `[ApiController]`

- **Decision**: Attribute-routed MVC controllers, not Minimal APIs.
- **Rationale**: Mirrors the target codebase and exercises the four-layer discipline
  (Constitution Article I) that the sample teaches. Controller classes give
  the architecture tests a concrete target (constructor-parameter rules, Article VI).
- **Alternatives considered**: Minimal APIs — fewer files, but endpoint lambdas blur the
  controller/service boundary the sample exists to demonstrate; FastEndpoints — third-party
  dependency with conventions the team does not use.

## R-003: Persistence — EF Core 10 InMemory provider

- **Decision**: `Microsoft.EntityFrameworkCore.InMemory`, seeded at startup by a Data-layer
  seeder.
- **Rationale**: Constitution Article IX requires `dotnet run` with zero external dependencies —
  no database, container, or tenant. Spec explicitly puts durable storage out of scope. EF Core
  (rather than a hand-rolled dictionary) keeps the repository/DbContext pattern realistic so
  swapping in a relational provider later is a one-line change.
- **Alternatives considered**: SQLite in-memory — relational semantics, but connection-lifetime
  management complicates a teaching sample; SQL Server via container — violates
  zero-dependency requirement; plain `ConcurrentDictionary` — abandons the EF Core patterns the
  sample teaches.
- **Known limitation** (recorded as a risk in plan.md): the InMemory provider is not
  relational and will not catch constraint or transaction bugs. Must be flagged in the README.

## R-004: DI container — Autofac with modules

- **Decision**: Autofac, with `RepositoryModule` in `.Data` and `ServiceModule` in `.Services`.
- **Rationale**: Constitution Article V mandates module-based registration discipline, and the
  existing team convention is Autofac modules. Modules keep each layer's registrations inside
  that layer's assembly.
- **Alternatives considered**: Built-in `Microsoft.Extensions.DependencyInjection` with
  extension methods per layer — viable, but the team convention (and Article V's naming) is
  Autofac modules; keeping the sample identical to the target codebase outweighs shedding a
  dependency.

## R-005: Validation — FluentValidation at the edge + domain guard clauses

- **Decision**: FluentValidation validators on request DTOs (field-shape rules: lengths,
  ranges, date ordering — FR-014..FR-016), plus guard clauses inside `EventProgram` enforcing
  the same invariants and all state-transition rules (FR-010..FR-012).
- **Rationale**: Field-shape rules belong at the HTTP edge where they can name failing fields
  in a 400 response (FR-017); invariants belong in the domain so no code path — service, test,
  or future consumer — can construct an invalid program. The deliberate duplication is the
  teaching point: the edge gives good error messages, the domain guarantees correctness.
- **Alternatives considered**: DataAnnotations — weaker composition, awkward cross-field rules
  (end-after-start); validation only in the domain — 400 responses would surface as exceptions
  with poorer field-level reporting; validation only at the edge — anaemic domain model that
  contradicts the sample's central lesson.

## R-006: Error shape — RFC 7807 ProblemDetails via exception-mapping middleware

- **Decision**: A single `ProblemDetailsExceptionMiddleware` maps domain exceptions to Problem
  Details responses: `ValidationException` → 400, `NotFoundException` → 404,
  `ConflictException` → 409, `ForbiddenException` → 403, unhandled → 500 with no detail leaked.
- **Rationale**: Constitution Article VII mandates RFC 7807 and precise status codes; FR-017
  requires one consistent error shape naming failing fields. Central middleware keeps
  controllers free of try/catch noise.
- **Alternatives considered**: `IExceptionHandler` (.NET 8+) — equivalent capability; explicit
  middleware is chosen because it is more visible to a reader following the request pipeline;
  Hellang.Middleware.ProblemDetails — solved this before .NET had it built in, now redundant.

## R-007: API documentation — built-in OpenAPI document + Scalar UI

- **Decision**: `Microsoft.AspNetCore.OpenApi` for the machine-readable document (FR-019) and
  Scalar for the interactive page.
- **Rationale**: Swashbuckle was removed from the .NET templates; the built-in generator is
  the current default. Scalar provides the interactive try-it-out experience the spec requires
  (SC-005).
- **Alternatives considered**: Swashbuckle/Swagger UI — no longer the platform default,
  maintenance concerns; NSwag — heavier, aimed at client generation the sample does not need.

## R-008: Testing — xUnit + FluentAssertions + WebApplicationFactory + NetArchTest

- **Decision**: Three test projects: unit (domain invariants, service logic),
  integration (`WebApplicationFactory`, one test per acceptance scenario in the spec),
  architecture (NetArchTest enforcing Constitution Article VI's four rules).
- **Rationale**: Article VI makes architecture tests the build gate, not review checklists.
  `WebApplicationFactory` exercises the real pipeline (routing, validation, middleware, DI)
  in-process with no external dependencies. The spec's acceptance scenarios map one-to-one
  onto integration tests, which defines the phase gate.
- **Alternatives considered**: NUnit/MSTest — no advantage over team convention;
  ArchUnitNET — richer rule language than NetArchTest but heavier API for four simple rules;
  Testcontainers — nothing to containerize with InMemory persistence.

## R-009: Lifecycle transitions as dedicated endpoints

- **Decision**: `POST /api/event-programs/{id}/publish` and `.../cancel` rather than
  `PATCH`-ing a `status` field.
- **Rationale**: Phase 3 gates *editing* and *publishing* on different Entra ID scopes.
  Distinct operations mean Phase 3 adds authorization attributes per endpoint and changes
  nothing else (Constitution Article VIII: no reshaping the service layer). Distinct endpoints
  also give precise 409 semantics for illegal transitions (FR-012).
- **Alternatives considered**: `PATCH /event-programs/{id} { "status": "published" }` — one
  endpoint, but authorization would have to inspect the request body, and validation error
  reporting for illegal transitions becomes conditional logic instead of routing.

## R-010: The authorization seam (Phase 3 preparation)

- **Decision**: `IEventProgramAuthorizationContext` in `.Services/Authorization` with
  `CanEdit` / `CanPublish` / `CanDelete` / `CurrentUserId`; `AllowAllAuthorizationContext`
  (all true, null user) registered in Phase 1; the service consults it before every mutation
  and throws `ForbiddenException` when denied.
- **Rationale**: Constitution Article VIII requires a named seam with a permissive default
  anywhere an authorization decision will eventually live. This is the one piece of "unused"
  code Phase 1 carries deliberately — it is what makes the Phase 3 diff small enough to read
  in a demo.
- **Alternatives considered**: No seam (add authorization in Phase 3 directly) — forces
  Phase 3 to modify service method signatures, violating Article VIII; ASP.NET Core
  policy-based authorization stubs in Phase 1 — pulls authentication machinery into a phase
  that ships unauthenticated by design.

## R-011: Identifier and timestamp conventions

- **Decision**: `Guid` primary keys (`BaseEntity<Guid>`); `DateTimeOffset` for all dates and
  timestamps; `CreatedAt`/`UpdatedAt` maintained by the entity itself.
- **Rationale**: Guids need no coordination from an in-memory store and match
  `IDatabaseRepository<T, K>`'s generic key. `DateTimeOffset` makes the "starts in the past"
  rule (FR-015) unambiguous across time zones. Entity-maintained timestamps keep FR-004 inside
  the domain rather than in EF save-hooks the InMemory provider handles inconsistently.
- **Alternatives considered**: `int` identity keys — needs the store to allocate,
  and Guids are the convention in the target codebase; `DateTime` (UTC) — loses offset
  information and invites `Kind` bugs.

## R-012: Paging defaults

- **Decision**: `page` (1-based, default 1) and `pageSize` (default 20, max 100); response
  carries `page`, `pageSize`, `totalCount`, `totalPages`; a page past the end returns an empty
  item list with `200`.
- **Rationale**: Spec assumption records "conventional defaults with an upper bound to protect
  the service"; the empty-page-not-error behavior is an explicit edge case in the spec.
- **Alternatives considered**: Cursor-based paging — more robust for large mutable datasets,
  needless complexity at ≤1,000 in-memory rows; unbounded `pageSize` — invites accidental
  full-table dumps once a real database is swapped in.
