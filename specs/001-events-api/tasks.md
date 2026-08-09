# Tasks: Event Programs API

**Input**: Design documents from `/specs/001-events-api/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/event-programs-api.yaml, quickstart.md

**Tests**: INCLUDED — the constitution makes architecture tests the build gate (Article VI) and
the phase gate requires a passing integration test per acceptance scenario. Test tasks precede
the code they cover; write them first and watch them fail.

**Organization**: Tasks are grouped by user story so each story is an independently testable
vertical slice over the shared domain.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Which user story the task belongs to (US1–US4, from spec.md)
- Every task names its exact file path(s)

## Path Conventions

Single web-service solution per plan.md: four source projects under `src/`, three test
projects under `tests/`.

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Solution skeleton with the constitution's four-layer shape wired in from the first commit.

- [X] T001 Create `EntraSample.sln` and four projects targeting `net10.0`: `src/EntraSample.Events.Domain` (classlib), `src/EntraSample.Events.Data` (classlib), `src/EntraSample.Events.Services` (classlib), `src/EntraSample.Events.Api` (web)
- [X] T002 Wire project references one direction only — Api → Services + Domain, Services → Data + Domain, Data → Domain; verify `src/EntraSample.Events.Domain/EntraSample.Events.Domain.csproj` contains zero `ProjectReference` elements (Constitution Article I)
- [X] T003 Add NuGet packages: `Microsoft.EntityFrameworkCore.InMemory` to `src/EntraSample.Events.Data`; `Autofac.Extensions.DependencyInjection`, `FluentValidation.AspNetCore`, `Microsoft.AspNetCore.OpenApi`, `Scalar.AspNetCore` to `src/EntraSample.Events.Api` (plus a direct `Microsoft.OpenApi` 2.11.0 pin to remediate the NU1903 advisory on the transitive 2.0.0)
- [X] T004 [P] Add repo-root `.editorconfig`, `.gitignore`, and `Directory.Build.props` enabling `TreatWarningsAsErrors` and `GenerateDocumentationFile` (CS1591 suppressed for test projects only)
- [X] T005 [P] Create test projects `tests/EntraSample.Events.UnitTests`, `tests/EntraSample.Events.IntegrationTests`, `tests/EntraSample.Events.ArchitectureTests` with xUnit + FluentAssertions everywhere, `NetArchTest.Rules` in ArchitectureTests, `Microsoft.AspNetCore.Mvc.Testing` in IntegrationTests; add them to the solution with references to the source projects

**Checkpoint**: `dotnet build` succeeds on the empty skeleton.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The domain core, persistence plumbing, DI modules, error middleware, and app bootstrap that every user story sits on.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete.

### Architecture guardrails (write first — they fail until the code lands)

- [X] T006 [P] Architecture test: no type outside the Data assembly references `ApplicationDbContext`, in `tests/EntraSample.Events.ArchitectureTests/DbContextContainmentTests.cs` (Article II/VI)
- [X] T007 [P] Architecture test: no controller constructor parameter type name ends in `Repository` or is `ApplicationDbContext`, in `tests/EntraSample.Events.ArchitectureTests/ControllerInjectionTests.cs` (Article IV/VI)
- [X] T008 [P] Architecture test: Domain types reference no other project assembly, in `tests/EntraSample.Events.ArchitectureTests/DomainIsolationTests.cs` (Article I/VI)
- [X] T009 [P] Architecture test: every entity type used with `BaseRepository<T, K>` derives from `BaseEntity<>`, in `tests/EntraSample.Events.ArchitectureTests/EntityConventionTests.cs` (Article III/VI)

### Domain core

- [X] T010 `BaseEntity<T>` with `Id` property in `src/EntraSample.Events.Domain/Common/BaseEntity.cs`
- [X] T011 [P] `EventProgramStatus` enum (`Draft`, `Published`, `Cancelled`) in `src/EntraSample.Events.Domain/Enums/EventProgramStatus.cs`
- [X] T012 [P] `DomainException`, `NotFoundException`, `ConflictException`, `ForbiddenException` in `src/EntraSample.Events.Domain/Exceptions/`
- [X] T013 [P] `ISpecification<T, K>` in `src/EntraSample.Events.Domain/Common/ISpecification.cs`
- [X] T014 Unit tests for `EventProgram` (write first, must fail): creation validation FR-014/FR-015/FR-016 with offending field names, legal transitions FR-010/FR-011, illegal transitions FR-012, editing a cancelled program, `CreatedAt`/`UpdatedAt` behavior — in `tests/EntraSample.Events.UnitTests/Domain/EventProgramTests.cs` (24 tests)
- [X] T015 `EventProgram` entity per data-model.md — private setters, static `Create` factory, `UpdateDetails` (past `StartsAt` allowed on update), `Publish`, `Cancel` — in `src/EntraSample.Events.Domain/Entities/EventProgram.cs`; makes T014 pass

### Persistence and composition plumbing

- [X] T016 `ApplicationDbContext` with `DbSet<EventProgram>` in `src/EntraSample.Events.Data/ApplicationDbContext.cs` and `EventProgramConfiguration` (max lengths, status conversion) in `src/EntraSample.Events.Data/Configurations/EventProgramConfiguration.cs`
- [X] T017 `IDatabaseRepository<T, K>` with the Article III method set (`GetByIdAsync`, `ListAllAsync`, `ListAsync(ISpecification<T,K>)`, `AddAsync`, `UpdateAsync`, `DeleteAsync`, `CountAsync(ISpecification<T,K>)`) in `src/EntraSample.Events.Data/Repositories/Interfaces/IDatabaseRepository.cs`
- [X] T018 `BaseRepository<T, K>` implementing `IDatabaseRepository<T, K>` against `ApplicationDbContext` in `src/EntraSample.Events.Data/Repositories/Database/BaseRepository.cs`
- [X] T019 [P] `IEventProgramAuthorizationContext` (`CanEdit`, `CanPublish`, `CanDelete`, `CurrentUserId`) and permissive `AllowAllAuthorizationContext` in `src/EntraSample.Events.Services/Authorization/` (Article VIII — the Phase 3 seam)
- [X] T020 `RepositoryModule` in `src/EntraSample.Events.Data/Modules/RepositoryModule.cs` and `ServiceModule` (registers the authorization context) in `src/EntraSample.Events.Services/Modules/ServiceModule.cs` (Article V); the DbContext is registered inside `RepositoryModule` (with a configurable InMemory database name) so it never appears in `Program.cs`
- [X] T021 `ProblemDetailsExceptionMiddleware` mapping `ValidationException`→400, `NotFoundException`→404, `ConflictException`→409, `ForbiddenException`→403, unhandled→500 with no detail leaked, each with its ProblemDetails `type` URI, in `src/EntraSample.Events.Api/Middleware/ProblemDetailsExceptionMiddleware.cs` (Article VII, FR-017); `DomainException`→400 with its field errors
- [X] T022 `Program.cs` bootstrap in `src/EntraSample.Events.Api/Program.cs`: Autofac host with both modules, InMemory `ApplicationDbContext` registration, FluentValidation auto-validation, exception middleware, OpenAPI document + Scalar UI at `/scalar` (FR-019); verified booting with OpenAPI and Scalar both responding 200
- [X] T023 `WebApplicationFactory` fixture with a uniquely named InMemory database per test class in `tests/EntraSample.Events.IntegrationTests/EventsApiFactory.cs`

**Checkpoint**: Solution builds; T014 unit tests green; architecture tests T006–T009 green; app starts (no endpoints yet).

---

## Phase 3: User Story 1 - Build and browse the catalogue (Priority: P1) 🎯 MVP

**Goal**: Create programs, browse the catalogue newest-starting-first with paging, retrieve one by id, and boot with six seeded programs — a working, demonstrable event catalogue.

**Independent Test**: Create several programs via POST, list them via GET (ordering + paging info), fetch one by id, and confirm a fresh start serves a non-empty seeded catalogue.

### Tests for User Story 1

- [X] T024 [P] [US1] Integration tests (write first, must fail) for US1 acceptance scenarios: valid create → 201 + `Location` + draft status; catalogue → 200 ordered by start date descending with paging metadata; get by id → 200 full details; fresh start → seeded non-empty catalogue (FR-018) — in `tests/EntraSample.Events.IntegrationTests/CatalogueTests.cs` (4 tests)

### Implementation for User Story 1

- [X] T025 [P] [US1] DTOs `CreateEventProgramRequest`, `EventProgramResponse`, `PagedResponse<T>` in `src/EntraSample.Events.Api/Contracts/` (Article VII — entities never cross the HTTP boundary)
- [X] T026 [US1] `IEventProgramRepository` (paged list ordered by `StartsAt` descending — FR-005) in `src/EntraSample.Events.Data/Repositories/Interfaces/IEventProgramRepository.cs`, implementation extending `BaseRepository<EventProgram, Guid>` in `src/EntraSample.Events.Data/Repositories/Database/EventProgramRepository.cs`, registered in `RepositoryModule`
- [X] T027 [US1] `EventProgramSeeder` producing the six programs from data-model.md, in `src/EntraSample.Events.Data/Seeding/EventProgramSeeder.cs`, invoked at startup through the Data layer (Article II); past-dated/non-draft seeds are built through the sanctioned domain behaviors (create future draft → `UpdateDetails` → transition)
- [X] T028 [P] [US1] Unit tests for service create/get/list against a mocked repository (NSubstitute): not-found path, authorization-context consultation on create, entity↔DTO delegation, page/pageSize clamping — in `tests/EntraSample.Events.UnitTests/Services/EventProgramServiceTests.cs` (6 tests)
- [X] T029 [US1] `IEventProgramService` in `src/EntraSample.Events.Services/Interfaces/IEventProgramService.cs` and `EventProgramService` (`CreateAsync`, `GetByIdAsync`, `ListAsync`; mutations consult `IEventProgramAuthorizationContext` first) in `src/EntraSample.Events.Services/EventProgramService.cs`, registered in `ServiceModule`; makes T028 pass (plus `PagedResult<T>` in `src/EntraSample.Events.Services/Models/PagedResult.cs`)
- [X] T030 [US1] `EventProgramsController` injecting `IEventProgramService` only, with `GET /api/event-programs`, `GET /api/event-programs/{id}`, `POST /api/event-programs`, each annotated with `[ProducesResponseType]` per contracts/event-programs-api.yaml — in `src/EntraSample.Events.Api/Controllers/EventProgramsController.cs`; makes T024 pass

**Checkpoint**: MVP — a browsable, seeded catalogue over three endpoints, all US1 tests green.

---

## Phase 4: User Story 2 - Keep program details correct (Priority: P2)

**Goal**: Update a program's details with the full validation rulebook enforced at the edge — invalid input yields 400 problems naming the failing fields.

**Independent Test**: Update an existing program's description/capacity and see them persist with an advanced `UpdatedAt`; submit each class of invalid input and see a 400 naming the field.

### Tests for User Story 2

- [X] T031 [P] [US2] Integration tests (write first, must fail): update persists and advances `UpdatedAt`; end-before-start → 400 naming both date fields; past start on create → 400; capacity 0/negative/over-limit → 400; blank/over-200-char title, over-2000-char description, blank/over-200-char location → 400; update of unknown id → 404 — in `tests/EntraSample.Events.IntegrationTests/ValidationAndUpdateTests.cs` (15 tests, including past-start-permitted-on-update)

### Implementation for User Story 2

- [X] T032 [P] [US2] `UpdateEventProgramRequest` DTO in `src/EntraSample.Events.Api/Contracts/UpdateEventProgramRequest.cs`
- [X] T033 [US2] `CreateEventProgramRequestValidator` and `UpdateEventProgramRequestValidator` mirroring FR-014–FR-016 (past-start rule on create only, per data-model.md) in `src/EntraSample.Events.Api/Validation/`; `Program.cs` gained an `InvalidModelStateResponseFactory` so ModelState 400s carry the same `.../validation-error` problem `type` as the middleware (FR-017)
- [X] T034 [US2] `UpdateAsync` on `IEventProgramService`/`EventProgramService` (checks `CanEdit`, throws `NotFoundException` on unknown id, delegates to `EventProgram.UpdateDetails`) in `src/EntraSample.Events.Services/EventProgramService.cs`, plus unit tests for the not-found and cancelled-conflict paths in `tests/EntraSample.Events.UnitTests/Services/EventProgramServiceTests.cs` (4 tests)
- [X] T035 [US2] `PUT /api/event-programs/{id}` → 204/400/404/409 in `src/EntraSample.Events.Api/Controllers/EventProgramsController.cs`; makes T031 pass

**Checkpoint**: US1 and US2 both green independently — catalogue is correctable and mistake-proof.

---

## Phase 5: User Story 3 - Manage the program lifecycle (Priority: P3)

**Goal**: Publish and cancel via dedicated endpoints with precise 409 state-conflict semantics; cancelled programs stay visible but read-only.

**Independent Test**: Take one program draft → published → cancelled, asserting each permitted transition returns 204, each forbidden one returns 409 with the state-conflict problem `type`, and the cancelled program remains in the catalogue.

### Tests for User Story 3

- [X] T036 [P] [US3] Integration tests (write first, must fail): publish draft → 204 then status published; re-publish → 409 with state-conflict `type`; cancel published → 204, still visible in catalogue; cancel cancelled → 409; edit cancelled → 409; transitions on unknown id → 404 — in `tests/EntraSample.Events.IntegrationTests/LifecycleTests.cs` (7 tests)

### Implementation for User Story 3

- [X] T037 [US3] `PublishAsync` and `CancelAsync` on `IEventProgramService`/`EventProgramService` (check `CanPublish`/`CanEdit`, throw `NotFoundException` on unknown id, delegate to `Publish()`/`Cancel()`) in `src/EntraSample.Events.Services/EventProgramService.cs`, plus unit tests for denial and conflict paths in `tests/EntraSample.Events.UnitTests/Services/EventProgramServiceTests.cs` (8 tests)
- [X] T038 [US3] `POST /api/event-programs/{id}/publish` and `POST /api/event-programs/{id}/cancel` → 204/404/409 in `src/EntraSample.Events.Api/Controllers/EventProgramsController.cs`; makes T036 pass

**Checkpoint**: Full lifecycle demonstrable end to end; the Phase 3 (Entra) seam is exercised on every mutation.

---

## Phase 6: User Story 4 - Find and prune programs (Priority: P4)

**Goal**: Filter the catalogue by status and free text, and permanently delete programs.

**Independent Test**: Seed varied programs, filter by each status and by search terms matching title/location, delete one and confirm it vanishes from list and direct retrieval.

### Tests for User Story 4

- [X] T039 [P] [US4] Integration tests (write first, must fail): status filter returns only matching programs; unrecognised status → 400 listing valid values; case-insensitive search matches title OR location; delete → 204 then list omits it and GET by id → 404; delete unknown id → 404; page past the end → 200 with empty items — in `tests/EntraSample.Events.IntegrationTests/SearchAndDeleteTests.cs` (8 tests)

### Implementation for User Story 4

- [X] T040 [US4] Extend `IEventProgramRepository`/`EventProgramRepository` with `SearchAsync(EventProgramStatus? status, string? search, int page, int pageSize)` returning items + total count, replacing the plain paged list (FR-006, FR-007) in `src/EntraSample.Events.Data/Repositories/`
- [X] T041 [US4] `SearchAsync` and `DeleteAsync` (checks `CanDelete`) on `IEventProgramService`/`EventProgramService` in `src/EntraSample.Events.Services/EventProgramService.cs`, plus unit tests in `tests/EntraSample.Events.UnitTests/Services/EventProgramServiceTests.cs` (6 tests; the two `ListAsync` tests became `SearchAsync` tests)
- [X] T042 [US4] Controller: `status`/`search` query parameters on the list endpoint with 400 (listing valid values) for unrecognised status, and `DELETE /api/event-programs/{id}` → 204/404 — in `src/EntraSample.Events.Api/Controllers/EventProgramsController.cs`; makes T039 pass. Query params bind to a `ListEventProgramsRequest` DTO with a `ListEventProgramsRequestValidator` so the unrecognised-status 400 carries the standard validation-error problem shape

**Checkpoint**: All four stories independently green; every FR covered.

---

## Phase 7: Polish & Cross-Cutting Concerns

- [X] T043 [P] XML doc comments on every public type stating its layer and architectural role (Article IX) across all four `src/` projects — audited all 33 public types; only the `Program` marker needed a layer note
- [X] T044 [P] `README.md` at repo root: how to run, seed data description, layer diagram, explicit notes that InMemory persistence and absent auth are Phase 1 choices with Phases 2–3 pending
- [X] T045 [P] `src/EntraSample.Events.Api/EntraSample.Events.Api.http` exercising all seven endpoints in demo order (create → browse → get → update → publish → cancel → delete)
- [X] T046 Validate `specs/001-events-api/quickstart.md` end to end: `dotnet run --project src/EntraSample.Events.Api` serves the Scalar UI and seeded data; generated OpenAPI document matches `specs/001-events-api/contracts/event-programs-api.yaml` (paths, status codes, schemas) — found and fixed one deviation: the generated document typed `status` as integer, so `EventProgramStatus` now carries `JsonStringEnumConverter`/`JsonStringEnumMemberName` (BCL-only) making schema and wire format both `draft`/`published`/`cancelled`
- [X] T047 Final gate: `dotnet build` with warnings-as-errors and `dotnet test` — all three suites green (46 unit + 6 architecture + 34 integration); verified zero `[Authorize]` attributes and zero Entra ID packages in the solution

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies
- **Foundational (Phase 2)**: Depends on Setup — BLOCKS all user stories
- **User Stories (Phases 3–6)**: Each depends only on Foundational; stories are ordered P1 → P4 for a single developer, and US2–US4 build most naturally on US1's controller/service files (same-file edits, so no [P] across stories)
- **Polish (Phase 7)**: After all desired stories

### Key task-level dependencies

- T015 (entity) needs T010–T012; T014 (its tests) needs only T010–T012 and precedes T015
- T018 needs T016+T017; T022 needs T020+T021; T023 needs T022
- T026/T027 need T016–T018; T029 needs T019+T026; T030 needs T025+T029
- T034/T037/T041 each extend `EventProgramService.cs` sequentially; T035/T038/T042 each extend `EventProgramsController.cs` sequentially
- T040 (SearchAsync) precedes T041/T042

### Within Each User Story

- Integration tests first (must fail), then DTOs/repositories, then service, then endpoints
- A story is complete when its checkpoint tests pass with all earlier stories still green

### Parallel Opportunities

- Setup: T004, T005 alongside T003
- Foundational: the four architecture tests T006–T009 together; T011–T013 together after T010; T019 alongside T016–T018
- Each story's integration-test task and DTO task ([P]) can start together the moment Foundational completes
- Polish: T043, T044, T045 together

## Parallel Example: User Story 1

```bash
# After Phase 2 completes, launch together:
Task: "T024 Integration tests for US1 scenarios in tests/EntraSample.Events.IntegrationTests/CatalogueTests.cs"
Task: "T025 DTOs in src/EntraSample.Events.Api/Contracts/"

# Then sequentially: T026 (repository) → T027 (seeder) ∥ T028 (service tests) → T029 (service) → T030 (controller)
```

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1 Setup → Phase 2 Foundational (the guardrail tests make the architecture self-enforcing from day one)
2. Phase 3 US1 → **STOP and VALIDATE**: `dotnet test` green, `dotnet run` serves a seeded, browsable catalogue at `/scalar`
3. Demo-able MVP: three endpoints + seed data

### Incremental Delivery

Each subsequent story (US2 validation/update → US3 lifecycle → US4 search/delete) adds a
vertical slice — new tests, new service methods, new endpoints — without breaking prior
stories. Stop at any checkpoint; the catalogue remains demonstrable throughout.

### Definition of Done

- All 47 tasks complete; architecture tests T006–T009 pass
- Every FR in spec.md traceable to a passing test; every acceptance scenario has a passing integration test
- `dotnet run --project src/EntraSample.Events.Api` serves seeded data at `/scalar` with zero external dependencies
- Zero `[Authorize]` attributes and zero Entra ID packages in the solution (Phase 3 comes later)
