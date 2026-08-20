# EntraSample Constitution

Non-negotiable principles. Every plan, task list, and implementation is checked against this
document. A plan that violates any article must be revised, not justified.

**Version**: 1.2.0 | **Ratified**: 2026-08-09 | **Last amended**: 2026-08-13

---

## Article I — Four-Layer Architecture

The solution enforces a strict four-layer dependency chain. Dependencies flow downward only.

```
EntraSample.Events.Api       (Web/API)   → Controllers, endpoints, DI composition
EntraSample.Events.Services  (Services)  → All business logic
EntraSample.Events.Data      (Data)      → Repositories, EF Core, ApplicationDbContext
EntraSample.Events.Domain    (Domain)    → Entities, enums, interfaces — no outward deps
```

| Layer | MAY reference | MUST NOT reference |
|---|---|---|
| Api | Services, Domain | Data, `ApplicationDbContext` |
| Services | Data (repository interfaces only), Domain | `ApplicationDbContext` |
| Data | Domain | Api, Services |
| Domain | *nothing* | everything |

Violations are build failures, not review comments. An architecture test enforces this
(Article VI).

### Article I, addendum — Shared Contracts

A fifth assembly, `EntraSample.Events.Contracts`, holds the request and response DTOs that
cross the HTTP boundary. It contains data shapes and enums only: no behaviour, no dependencies
on any other project, and no reference to EF Core or ASP.NET Core.

`EntraSample.Events.Api` and `EntraSample.Events.Client` may both reference it. Nothing else
may. `Contracts` is not a substitute for `Domain` — Domain holds behaviour and invariants and
stays server-side; Contracts is the wire format and nothing more.

The web application (`EntraSample.Events.Web`) MUST NOT reference `Api`, `Services`, `Data`,
or `Domain`. Its only route to data is `Client`, over HTTP.

## Article II — DbContext Containment

`ApplicationDbContext` may be constructed, injected, or referenced **only** inside
`EntraSample.Events.Data`. There are no exceptions in this sample. Seeding runs through a
repository or a dedicated `Data`-layer seeder, never from `Program.cs` directly.

## Article III — Repository Pattern

- Every entity persists through a repository interface in
  `EntraSample.Events.Data.Repositories.Interfaces`, extending `IDatabaseRepository<T, K>`.
- Implementations live in `EntraSample.Events.Data.Repositories.Database` and extend
  `BaseRepository<T, K>`.
- `BaseRepository<T, K>` exposes: `GetByIdAsync`, `ListAllAsync`, `ListAsync(ISpecification<T,K>)`,
  `AddAsync`, `UpdateAsync`, `DeleteAsync`, `CountAsync(ISpecification<T,K>)`.
- All entities extend `BaseEntity<T>` where `T` is `Guid` or `int`.
- Query filtering beyond `GetByIdAsync` goes through specifications or explicit named repository
  methods — never by returning `IQueryable` across a layer boundary.

## Article IV — Service Layer Ownership

- Controllers inject **service interfaces only**. Injecting a repository or a DbContext into a
  controller is forbidden.
- Business rules, validation beyond model binding, and orchestration across repositories live in
  services.
- Services are stateless and constructor-injected.

## Article V — Registration Discipline

- Repositories are registered in `RepositoryModule.cs`.
- Services are registered in `ServiceModule.cs`.
- No inline `services.AddScoped<...>()` for domain types scattered through `Program.cs`.

## Article VI — Verifiable Architecture

The solution contains an architecture test suite that fails the build when:

- `ApplicationDbContext` is referenced outside the Data assembly
- a controller constructor parameter type name ends in `Repository`
- a Domain type references any other project assembly
- an entity in a repository does not derive from `BaseEntity<>`

Manual checklists are advisory; the tests are the gate.

## Article VII — Contract-First API

- Controllers accept and return DTOs. Domain entities never cross the HTTP boundary.
- Errors follow HTTP Problem Details (RFC 7807).
- Every endpoint is described in OpenAPI with accurate response types and status codes.
- Status codes are used precisely: `201` + `Location` on create, `204` on update/delete,
  `404` for missing resources, `400` for validation, `409` for state conflicts.

## Article VIII — Security Is a Phase, Not an Afterthought

Phases 1 and 2 ship **unauthenticated by design**, so that Phase 3's diff is a complete,
self-contained demonstration of Entra ID integration. However:

- No design decision in Phase 1 or 2 may make Phase 3 require reshaping the service layer.
- Anywhere an authorization decision will eventually live, Phase 1 places a named seam with a
  permissive default implementation.
- Secrets are never committed. Configuration uses `appsettings.json` for non-secrets and user
  secrets / environment variables for everything else, from Phase 1 onward.

## Article IX — Demonstrability

This is teaching code. Therefore:

- Phases 1 and 2 run with `dotnet run` and no external dependencies. Phase 3 requires an Entra ID
  tenant and is documented as such. Every phase boundary is a commit that runs green on its own
  terms, and the pre-Phase-3 tag remains runnable by a reader without a tenant.
- Persistence is EF Core InMemory, seeded at startup with realistic sample data.
- Clarity outweighs cleverness. A reader should follow Controller → Service → Repository →
  DbContext in one pass.
- Every public type carries an XML doc comment explaining its role in the architecture.

## Article X — Commit and Branch Conventions

- Branches: `type/short-description` where type is `feature`, `fix`, or `chore`.
- Conventional commits: `type(scope): message`, lowercase, under 100 characters.
- One Spec Kit feature per branch. Artifacts (`spec.md`, `plan.md`, `tasks.md`) are committed
  before implementation begins.

---

## Governance

Amendments require a version bump and a note in the amendment log below. The constitution
supersedes any conflicting guidance in a spec, plan, or task list. When an agent detects a
conflict, it stops and surfaces the conflict rather than choosing.

### Amendment log

| Version | Date | Change |
|---|---|---|
| 1.0.0 | 2026-08-09 | Initial ratification |
| 1.1.0 | 2026-08-10 | Article I addendum — Shared Contracts: fifth assembly `EntraSample.Events.Contracts` for wire-format DTOs; `Web` forbidden from referencing any server assembly (prerequisite for feature `002-events-web-client`) |
| 1.2.0 | 2026-08-13 | Article IX amended: Phase 3 is exempted from the zero-external-dependencies rule and requires an Entra ID tenant, since Phase 3b (delegated sign-in) cannot run without one; the pre-Phase-3 tag remains runnable without a tenant (prerequisite for feature `004-web-entra-auth`) |
