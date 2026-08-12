# Tasks: Secure Event Programs API with Microsoft Entra ID

**Input**: Design documents from `/specs/003-api-entra-id/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/{permission-model.md,error-responses.md}, quickstart.md

**Tests**: INCLUDED — the constitution makes architecture tests the build gate (Article VI) and
the phase gate requires the negative (401/403) cases the source material calls "the tests that
actually demonstrate Phase 3 works." Test tasks precede the code they cover; write them first and
watch them fail.

**Organization**: Tasks are grouped by user story so each story is an independently testable
vertical slice. Note on this feature's shape: several stories (US2, US3) add no new production
code — they lock in, with dedicated tests, behavior that Foundational (US2) or US1 (US3) already
delivers. That is intentional, not a gap: FallbackPolicy blocks anonymous callers globally the
moment it's configured, and the four-permission gate is enforced uniformly by one set of
controller attributes, so per-story "implementation" work concentrates in Foundational and US1.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Which user story the task belongs to (US1–US4, from spec.md)
- Every task names its exact file path(s)

## Path Conventions

Single web-service solution per plan.md: everything lands in the existing `Api` project plus
test-only additions. No new source project. `Services`, `Data`, `Domain`, `Contracts`, `Client`,
and `Web` are untouched except for two doc-comment corrections (T018).

---

## Phase 1: Setup

**Purpose**: Bring in the auth library and the (non-secret) configuration shape it needs.

- [X] T001 Add `Microsoft.Identity.Web` package reference to `src/EntraSample.Events.Api/EntraSample.Events.Api.csproj` (let the CLI resolve the latest version, matching the project's existing unpinned-version convention)
- [X] T002 [P] Add an `AzureAd` configuration section (`Instance`, `TenantId`, `ClientId`, `Audience` — placeholder values, no secret) to `src/EntraSample.Events.Api/appsettings.json` per data-model.md; real tenant/client IDs for a live run come from user-secrets or environment variables, never committed (Constitution Article VIII)

**Checkpoint**: `dotnet build` succeeds with the new package and config section.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Real authentication end to end — every endpoint requires a valid token, every
authentication/authorization failure returns a Problem Details body, and the existing Phase 1
integration test suite stays green under the new pipeline. No user-story work can begin until
this is true.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete.

- [X] T003 [P] `ProblemDetailsAuthorizationResultHandler` (`IAuthorizationMiddlewareResultHandler` decorator; on challenge → 401, on forbid → 403, writes the `ProblemDetails` shapes in contracts/error-responses.md; otherwise delegates to the default handler) in `src/EntraSample.Events.Api/Security/ProblemDetailsAuthorizationResultHandler.cs` (research.md R4)
- [X] T004 `Program.cs`: `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"))`; `AddAuthorization` with `FallbackPolicy = RequireAuthenticatedUser`; register T003's handler as the app's `IAuthorizationMiddlewareResultHandler`; `app.UseAuthentication()` then `app.UseAuthorization()`, both before `app.MapControllers()` — in `src/EntraSample.Events.Api/Program.cs` (depends on T003)
- [X] T005 [P] `TestAuthHandler` (an `AuthenticationHandler<AuthenticationSchemeOptions>` that issues a `ClaimsPrincipal` carrying whatever `role` claims a test supplies via a header or configured options) in `tests/EntraSample.Events.IntegrationTests/Support/TestAuthHandler.cs`
- [X] T006 `EventsApiFactory.ConfigureWebHost`: `ConfigureTestServices` registers the `"Test"` scheme as the default authenticate/challenge scheme and keeps `AllowAllAuthorizationContext` as the resolved `IEventProgramAuthorizationContext` for any test that doesn't need permission differentiation — in `tests/EntraSample.Events.IntegrationTests/EventsApiFactory.cs` (depends on T005)
- [X] T007 Run `dotnet test`; confirm every existing Phase 1/2 integration test (`CatalogueTests`, `LifecycleTests`, `SearchAndDeleteTests`, `ValidationAndUpdateTests`) still passes now that `FallbackPolicy` requires authentication on every request; adjust `EventsApiFactory`/`TestAuthHandler` defaults if any existing test relies on an implicit anonymous call (depends on T004, T006)

**Checkpoint**: An anonymous request to any endpoint returns a 401 Problem Details body; every
Phase 1 integration test is green again under the `"Test"` scheme; no permission is yet
differentiated (`AllowAllAuthorizationContext` still resolved for every caller).

---

## Phase 3: User Story 1 - Authorized service client manages event programs (Priority: P1) 🎯 MVP

**Goal**: A fully-permissioned service client can perform every action the API exposes, through
the real four-permission gate — not just because authentication passed.

**Independent Test**: Register one service client with every available permission, obtain a
credential, and call each category of endpoint (view, create/modify/remove, publish, cancel) — all
must succeed.

### Tests for User Story 1

- [X] T008 [P] [US1] Unit tests (write first, must fail): `EntraAuthorizationContext.CanEdit` is `true` when the caller's role claims contain `EventPrograms.Write` OR `EventPrograms.Cancel` (and only then); `CanPublish` is `true` only for `EventPrograms.Publish`; `CanDelete` is `true` only for `EventPrograms.Write` — in `tests/EntraSample.Events.UnitTests/Security/EntraAuthorizationContextTests.cs`
- [X] T009 [P] [US1] Integration test (write first, must fail): a caller whose token carries all four role claims (`Read`, `Write`, `Publish`, `Cancel`) succeeds with the status codes in contracts/permission-model.md on `List`, `GetById`, `Create`, `Update`, `Publish`, `Cancel`, `Delete` — in `tests/EntraSample.Events.IntegrationTests/AuthorizationTests.cs`

### Implementation for User Story 1

- [X] T010 [US1] `EntraAuthorizationContext` implementing `IEventProgramAuthorizationContext`: `CanEdit`/`CanPublish`/`CanDelete` per the claim mapping in data-model.md (research.md R3); `CurrentUserId` returns `null` for now (completed in User Story 4) — in `src/EntraSample.Events.Api/Security/EntraAuthorizationContext.cs`; makes T008 pass — **note**: implemented the full `oid`→`azp`→`appid` precedence now (research.md R3's mapping was unambiguous), so T016 (User Story 4) will find `CurrentUserId` already done and only need its dedicated tests
- [X] T011 [US1] `Program.cs`: register `EntraAuthorizationContext`, overriding `AllowAllAuthorizationContext`, by adding `container.RegisterType<EntraAuthorizationContext>().As<IEventProgramAuthorizationContext>().InstancePerLifetimeScope();` immediately after `container.RegisterModule(new ServiceModule())` in the existing `ConfigureContainer` callback — in `src/EntraSample.Events.Api/Program.cs` (depends on T010)
- [X] T012 [US1] `EventProgramsController`: add `[Authorize]` at the class level and `[RequiredScopeOrAppPermission(AcceptedScope = [...], AcceptedAppPermission = [...])]` on each action exactly per contracts/permission-model.md (`List`/`GetById` → `Read`; `Create`/`Update`/`Delete` → `Write`; `Publish` → `Publish`; `Cancel` → `Cancel`) — attributes only, method bodies unchanged — in `src/EntraSample.Events.Api/Controllers/EventProgramsController.cs`; makes T009 pass (depends on T011)

**Checkpoint**: MVP — a fully-permissioned Postman client can exercise the entire event program
lifecycle through real Entra ID enforcement.

---

## Phase 4: User Story 2 - Anonymous access is blocked (Priority: P1)

**Goal**: Confirm, against the real controller (now carrying US1's attributes), that no
unauthenticated request ever reaches business logic or discloses data.

**Independent Test**: Call each category of endpoint with no credential supplied and confirm every
one is rejected as unauthenticated, with no event program data returned.

### Tests for User Story 2

- [X] T013 [P] [US2] Integration tests: a request with no `Authorization` header returns 401 with the `.../unauthorized` Problem Details body on both a read action (`List`) and a write action (`Create`); a request with an expired or malformed token returns 401 identically — appended to `tests/EntraSample.Events.IntegrationTests/AuthorizationTests.cs` — required extending `TestAuthHandler` with an `InvalidTokenMarker` convention (an `Authorization` header value containing `"invalid"` fails authentication outright) since the fake scheme had no other way to simulate a malformed/expired real token

No new production code in this phase — it locks in behavior `FallbackPolicy` (T004) already
delivers, now proven against the fully-attributed controller from User Story 1.

**Checkpoint**: User Stories 1 and 2 both green independently.

---

## Phase 5: User Story 3 - Fine-grained permission boundaries are enforced (Priority: P2)

**Goal**: Prove the four permissions are independent — holding one never implies another, even on
the same resource.

**Independent Test**: Register a second service client with only view permission, obtain its
credential, and confirm it can view data but is denied for create/modify/delete/publish/cancel
actions, each with a response distinguishable from the "not authenticated" case.

### Tests for User Story 3

- [X] T014 [P] [US3] Integration tests: a caller with only the `Read` role succeeds on `List`/`GetById` and receives 403 (`.../forbidden`) on `Create`/`Update`/`Delete`/`Publish`/`Cancel`; a caller with `Write` + `Publish` (no `Cancel`) succeeds on `Create`/`Update`/`Delete`/`Publish` and receives 403 on `Cancel`; a caller with only `Cancel` succeeds on `Cancel` and receives 403 on `Create` — appended to `tests/EntraSample.Events.IntegrationTests/AuthorizationTests.cs`

No new production code — this phase is what actually exercises, end to end, the `CanEdit`
OR-mapping built in User Story 1 (research.md R3): it proves the redundant service-layer check
never produces a different outcome than the controller attribute already guaranteed.

**Checkpoint**: User Stories 1–3 all green independently; the four permissions are demonstrably
independent of one another.

---

## Phase 6: User Story 4 - Calling application is identifiable (Priority: P3)

**Goal**: The identity of the calling application is resolvable from its token, for future audit
use (spec FR-007 — availability now, not persistence or display).

**Independent Test**: After a service client performs an authorized action, confirm the identity
of the calling application is available in association with that action.

### Tests for User Story 4

- [X] T015 [P] [US4] Unit tests (write first, must fail): `EntraAuthorizationContext.CurrentUserId` resolves the `oid` claim when present, else `azp`, else `appid`, else `null` — appended to `tests/EntraSample.Events.UnitTests/Security/EntraAuthorizationContextTests.cs` — passed immediately (not "must fail") since T016 was already done

### Implementation for User Story 4

- [X] T016 [US4] `EntraAuthorizationContext.CurrentUserId`: implement the `oid` → `azp` → `appid` → `null` precedence — in `src/EntraSample.Events.Api/Security/EntraAuthorizationContext.cs`; makes T015 pass — done ahead of schedule in T010 (Phase 3)

**Checkpoint**: All four user stories independently green.

---

## Phase 7: Polish & Cross-Cutting Concerns

- [X] T017 [P] Bearer security scheme for the Scalar/OpenAPI UI (`AddDocumentTransformer`, research.md R7) in `src/EntraSample.Events.Api/Program.cs` — needed a `Microsoft.OpenApi` 2.11.0 namespace fixup (types moved from `Microsoft.OpenApi.Models` to `Microsoft.OpenApi`) and an explicit `SecuritySchemes ??= new Dictionary<...>()` since that property is independently nullable, not covered by narrowing `Components`
- [X] T018 [P] Correct the stale Phase 1 doc comments claiming the Phase 3 registration change happens inside `ServiceModule.cs` (it happens in `Program.cs` instead — research.md R2) — in `src/EntraSample.Events.Services/Modules/ServiceModule.cs` and `src/EntraSample.Events.Services/Authorization/AllowAllAuthorizationContext.cs`
- [X] T019 [P] `README.md`: add a Phase 3a section — a real Entra ID tenant and Postman are required for the live demo; `dotnet test` itself stays zero-dependency via the `"Test"` scheme; link to `specs/003-api-entra-id/quickstart.md` — also corrected the intro paragraph and the "Deliberate choices" bullet, and added a note to the "Run" section: the API now requires a token on every request, so the Phase 2 web client (no token yet) will 401 until Phase 3b — confirmed by actually starting the API and hitting it unauthenticated (verified 401)
- [ ] T020 Validate `specs/003-api-entra-id/quickstart.md` end to end against a real Entra ID tenant: §3 token acquisition, §4 fully-permissioned calls, §5 read-only 403 demonstration — record any deviation found and fix it in quickstart.md or the code, whichever is wrong — **DEFERRED**: no Entra ID tenant or Postman access in this environment, so the real OAuth2 flow could not be run. Verified everything checkable without a tenant: `appsettings.json`'s `AzureAd` section matches §2's shape exactly (`Instance`/`TenantId`/`ClientId`/`Audience`); the exact status codes §4/§5 promise (200/201/204/401/403) are already proven by `AuthorizationTests` using the same claims-based `RequiredScopeOrAppPermission`/`FallbackPolicy` logic a real token would trigger, and a live anonymous call against the running API was manually confirmed to return 401. Remaining: §3's real token acquisition and the live Postman 200-vs-403 demonstration need a real tenant — run manually per quickstart.md when available
- [X] T021 Final gate: `dotnet build` with warnings-as-errors and `dotnet test` — all three suites green; confirm the architecture test suite (Article VI) needed zero new rules and passes unmodified — warnings-as-errors is already solution-wide via `Directory.Build.props`, so every build this session ran under that gate; `dotnet build` is 0 warnings/0 errors and `dotnet test` is 196/196 green (57 unit + 12 architecture + 86 web-unit + 41 integration); `git status`/`git diff --stat` on `tests/EntraSample.Events.ArchitectureTests/` confirms zero changes to that project

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies
- **Foundational (Phase 2)**: Depends on Setup — BLOCKS all user stories
- **User Stories (Phases 3–6)**: Each depends only on Foundational for its tests to be
  meaningful, but US2/US3/US4 also depend on US1's controller attributes being in place for their
  *tests* to exercise real behavior (a 403 test is meaningless before any attribute exists to
  produce a 403) — so within a single-developer flow, follow the phase order below even though
  the stories are conceptually independent
- **Polish (Phase 7)**: After all desired stories

### Key task-level dependencies

- T004 needs T003 (registers the handler it creates)
- T006 needs T005 (registers the scheme it creates)
- T007 needs T004 + T006 (exercises the pipeline both create)
- T010 (unit-tested by T008) precedes T011 (registration) precedes T012 (attributes, tested by T009)
- T013/T014 need T012 (attributes must exist to produce the 401/403 they assert on)
- T016 (implementation) needs T015's test written first, and both extend the same file as T010

### Within Each User Story

- Tests first (must fail), then implementation (where any exists)
- A story is complete when its checkpoint tests pass with all earlier stories still green

### Parallel Opportunities

- Setup: T001, T002 together
- Foundational: T003 alongside T005 (different files); T004 and T006 each depend on one of those but not on each other, so they can proceed in parallel once their respective prerequisite lands
- US1: T008 and T009 together (different test files); implementation T010→T011→T012 is sequential (same-file/same-seam edits)
- US2, US3, US4's test tasks (T013, T014, T015) can all be drafted in parallel once US1's attributes (T012) land, since each targets a different set of assertions in the same shared `AuthorizationTests.cs` file (coordinate to avoid merge conflicts, or split into separate files per story if working concurrently)
- Polish: T017, T018, T019 together

## Parallel Example: User Story 1

```bash
# Launch both test tasks together:
Task: "T008 Unit tests for EntraAuthorizationContext claim mapping in tests/EntraSample.Events.UnitTests/Security/EntraAuthorizationContextTests.cs"
Task: "T009 Integration test for fully-permissioned caller in tests/EntraSample.Events.IntegrationTests/AuthorizationTests.cs"

# Then sequentially: T010 (EntraAuthorizationContext) → T011 (Autofac registration) → T012 (controller attributes)
```

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1 Setup → Phase 2 Foundational (authentication and the error-shape/test-infra guardrails are real from here on)
2. Phase 3 US1 → **STOP and VALIDATE**: `dotnet test` green; a real Postman call with a
   fully-permissioned token succeeds on all seven endpoints
3. Demo-able MVP: the whole API is Entra-ID-protected and a legitimate caller loses nothing

### Incremental Delivery

Each subsequent story (US2 anonymous-blocking proof → US3 permission-boundary proof → US4
identity resolution) adds test coverage — and, for US4 only, one small piece of production code —
without touching what came before. Stop at any checkpoint; the API remains fully demonstrable
throughout.

### Definition of Done

- All 21 tasks complete; the existing architecture test suite (Article VI) passes unmodified
- Every FR in spec.md traceable to a passing test; every acceptance scenario across all four user
  stories has a passing integration or unit test
- `dotnet test` passes all three suites using only the `"Test"` scheme — zero calls to a real
  Entra ID tenant
- With a real tenant, every call in quickstart.md §4/§5 returns the status code shown, including
  the side-by-side 200-vs-403 demonstration (spec SC-004)
