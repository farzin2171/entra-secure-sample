# Tasks: Event Programs API

**Feature**: `001-events-api` | **Plan**: `plan.md`

`[P]` = parallelisable with the task above it. Tasks are ordered so tests precede the code
they cover.

## Setup

- **T001** Create `EntraSample.sln` and four class-library/web projects per `plan.md` structure,
  targeting `net10.0`.
- **T002** Wire project references one direction only: `Api → Services → Data → Domain`. Add
  `Api → Domain`. Verify `Domain.csproj` has zero `ProjectReference` elements.
- **T003** Add packages: `Microsoft.EntityFrameworkCore.InMemory`, `Autofac.Extensions.DependencyInjection`,
  `FluentValidation.AspNetCore`, `Scalar.AspNetCore`.
- **T004** [P] Add `.editorconfig`, `Directory.Build.props` with `TreatWarningsAsErrors` and
  `GenerateDocumentationFile`, and a `.gitignore`.
- **T005** [P] Create the three test projects with xUnit, FluentAssertions, NetArchTest.Rules,
  and `Microsoft.AspNetCore.Mvc.Testing`.

## Architecture guardrails (write these first — they fail until the code lands)

- **T006** In `ArchitectureTests`, assert no type outside the `Data` assembly references
  `ApplicationDbContext`.
- **T007** Assert no controller constructor parameter type name ends in `Repository` or is
  `ApplicationDbContext`.
- **T008** Assert `Domain` types depend on no other project assembly.
- **T009** Assert every type passed as `T` to a `BaseRepository<T, K>` derives from `BaseEntity<>`.

## Domain layer

- **T010** `BaseEntity<T>` with an `Id` property.
- **T011** [P] `EventProgramStatus` enum: `Draft`, `Published`, `Cancelled`.
- **T012** [P] `DomainException`, `NotFoundException`, `ConflictException`, `ForbiddenException`.
- **T013** Unit tests for `EventProgram`: creation validation (FR-014, FR-015, FR-016), each legal
  transition (FR-010, FR-011), each illegal transition (FR-012), and editing a cancelled program.
- **T014** `EventProgram` entity with private setters, `Create` factory, `UpdateDetails`,
  `Publish`, `Cancel`. Make T013 pass.
- **T015** [P] `ISpecification<T, K>`.

## Data layer

- **T016** `ApplicationDbContext` with a `DbSet<EventProgram>` and `EventProgramConfiguration`
  applying max lengths and the status conversion.
- **T017** `IDatabaseRepository<T, K>` interface with the Article III method set.
- **T018** `BaseRepository<T, K>` implementing it against `ApplicationDbContext`.
- **T019** `IEventProgramRepository` adding `Task<(IReadOnlyList<EventProgram> Items, int Total)>
  SearchAsync(EventProgramStatus? status, string? search, int page, int pageSize)`.
- **T020** `EventProgramRepository` implementing it, ordering by `StartsAt` descending (FR-005,
  FR-006, FR-007).
- **T021** `EventProgramSeeder` producing six programs across all three statuses (FR-018).
- **T022** `RepositoryModule` registering the repository as its interface (Article V).

## Services layer

- **T023** `IEventProgramAuthorizationContext` and `AllowAllAuthorizationContext`.
- **T024** [P] `IEventProgramService` with `SearchAsync`, `GetByIdAsync`, `CreateAsync`,
  `UpdateAsync`, `PublishAsync`, `CancelAsync`, `DeleteAsync`.
- **T025** Unit tests for `EventProgramService` against a mocked repository: not-found paths,
  the authorization-context denial path, and correct delegation.
- **T026** `EventProgramService` implementation. Every mutation checks the authorization context
  first and throws `ForbiddenException` when denied. Make T025 pass.
- **T027** `ServiceModule` registering the service and the permissive authorization context.

## API layer

- **T028** Request/response DTOs in `Api/Contracts` (FR-001, FR-008). Domain entities must not
  appear in any public controller signature.
- **T029** [P] FluentValidation validators mirroring FR-014 through FR-016.
- **T030** `ProblemDetailsExceptionMiddleware` mapping the exception table in `plan.md` (FR-017).
- **T031** `EventProgramsController` with the seven endpoints from `plan.md`, annotated with
  `[ProducesResponseType]` for every documented status code.
- **T032** `Program.cs`: Autofac host, InMemory DbContext registration, validation pipeline,
  middleware, OpenAPI document, Scalar UI at `/scalar`, seeder invocation at startup (FR-019).

## Integration tests

- **T033** `WebApplicationFactory` fixture with a uniquely-named InMemory database per test class.
- **T034** One integration test per acceptance scenario 1–7 in `spec.md`.
- **T035** One integration test per edge case listed in `spec.md`, asserting both the status code
  and the Problem Details `type` and field names.
- **T036** Test that requesting a page past the last returns an empty page with `200`, not `404`.

## Polish

- **T037** XML doc comments on every public type, stating its layer and role (Article IX).
- **T038** `README.md` at the repo root: how to run, what the seed data is, the layer diagram,
  and an explicit note that InMemory and the absent auth are Phase 1 choices with Phase 3 pending.
- **T039** [P] `EntraSample.Events.Api.http` file exercising all seven endpoints in order.
- **T040** Run `dotnet build` with warnings-as-errors and `dotnet test`. All three suites green.

## Definition of done

- [ ] All 40 tasks complete
- [ ] Architecture tests T006–T009 pass
- [ ] Every FR in `spec.md` traceable to a passing test
- [ ] `dotnet run --project src/EntraSample.Events.Api` serves seeded data at `/scalar` with no
      external dependencies
- [ ] Zero `[Authorize]` attributes and zero Entra ID packages in the solution
