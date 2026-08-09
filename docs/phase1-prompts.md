# Spec Kit prompts — Phase 1

If you'd rather have the agent generate the artifacts than drop in the ones I wrote, paste these
in order. Review the output of each before running the next — that review is the whole point of
spec-driven development.

## 1. Constitution (run once for the whole project)

```
/speckit.constitution

Establish the principles for a teaching sample that demonstrates securing an ASP.NET Core
MVC + API pair with Microsoft Entra ID, built in three phases.

Non-negotiable architectural rules, adapted from our production standard:

Strict four-layer dependency chain, downward only:
  Api → Services → Data → Domain
- Api may reference Services and Domain. Never Data. Never ApplicationDbContext.
- Services may reference Data repository interfaces and Domain. Never ApplicationDbContext.
- Data may reference Domain only.
- Domain references nothing.
- ApplicationDbContext is permitted ONLY inside the Data assembly. No exceptions in this sample.
- Every entity extends BaseEntity<T> where T is Guid or int.
- Repository interfaces in Data.Repositories.Interfaces extending IDatabaseRepository<T,K>;
  implementations in Data.Repositories.Database extending BaseRepository<T,K>.
- Repositories registered in RepositoryModule.cs, services in ServiceModule.cs, via Autofac.
- Controllers inject service interfaces only — never repositories, never DbContext.

Additional principles:
- These rules must be enforced by an automated architecture test suite, not a manual checklist.
- Controllers accept and return DTOs; domain entities never cross the HTTP boundary.
- Errors follow RFC 7807 Problem Details.
- Phase 1 and 2 ship unauthenticated by design so that Phase 3's diff is the complete security
  story. But Phase 1 must place a named authorization seam with a permissive default so Phase 3
  requires no reshaping of the service layer.
- The sample must run with `dotnet run` and zero external dependencies: no database, no
  container, no tenant. EF Core InMemory, seeded at startup.
- Clarity over cleverness. A reader follows Controller → Service → Repository → DbContext in
  one pass. Every public type carries an XML doc comment stating its layer and role.
- Conventional commits, lowercase, under 100 characters. Branches: type/short-description.
```

## 2. Specify

```
/speckit.specify

Build an API for managing event programs — the schedule of conferences, workshops, and webinars
an organization runs. This is Phase 1 of 3; Phase 2 adds an MVC front end, Phase 3 secures both
with Microsoft Entra ID.

An event coordinator maintains the organization's programme. She adds a workshop with a title,
description, venue, capacity, and start and end dates. She browses the full catalogue with paging,
filters by status and by a text search over title and location, corrects details, publishes a
program once locked, and cancels it if a speaker withdraws. She can also delete a program.

A program is a draft when created. Draft may become published. Draft or published may become
cancelled. No other transition is legal. A cancelled program cannot be edited.

Validation rules: end must be strictly after start; start must not be in the past at creation;
capacity between 1 and 100000; title non-blank and at most 200 characters; description at most
2000; location non-blank and at most 200.

The API starts with realistic seeded sample data so it is demonstrable immediately, and publishes
a machine-readable endpoint description with an interactive page for exercising it.

Out of scope for this phase: authentication and authorization of any kind, any user interface,
attendee registration or ticketing, durable storage surviving restart, notifications, recurring
events, soft delete or audit history.
```

Then run `/speckit.clarify` and answer anything it flags before planning.

## 3. Plan

```
/speckit.plan

.NET 10. ASP.NET Core MVC controllers with [ApiController] — not Minimal APIs, because the
sample exists to demonstrate the layering. EF Core 10 with Microsoft.EntityFrameworkCore.InMemory.
Autofac for DI, via RepositoryModule and ServiceModule. FluentValidation on request DTOs, with
domain invariants enforced inside the entity via private setters and a static Create factory.
RFC 7807 Problem Details via a global exception-mapping middleware. Built-in OpenAPI document
with Scalar for the UI. xUnit, FluentAssertions, WebApplicationFactory for integration tests,
and NetArchTest.Rules for the architecture suite the constitution requires.

Model status transitions as separate endpoints (POST /{id}/publish, POST /{id}/cancel) rather
than a PATCH on a status field, because Phase 3 will gate editing and publishing on different
Entra ID scopes.

Define the Phase 3 seam now: an IEventProgramAuthorizationContext in the Services layer exposing
CanEdit, CanPublish, CanDelete, and CurrentUserId, with an AllowAllAuthorizationContext
implementation registered in Phase 1. The service consults it before every mutation. Phase 3
swaps the implementation and touches nothing else.
```

## 4. Tasks, check, implement

```
/speckit.tasks
```
```
/speckit.analyze
```
Fix anything it surfaces, then:
```
/speckit.implement
```

## Before you move to Phase 2

Confirm the phase gate in `tasks.md`: three green test suites, Scalar serving seeded data, and
zero Entra ID surface area in the solution. If any auth crept in early, pull it back out — Phase
3's value as a demo depends on that diff being complete.
