---

description: "Task list template for feature implementation"
---

# Tasks: Web Front-End Authentication

**Input**: Design documents from `specs/004-web-entra-auth/`
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md),
[data-model.md](./data-model.md), [contracts/forbidden-handling.md](./contracts/forbidden-handling.md),
[quickstart.md](./quickstart.md)

**Tests**: Included. The spec's own Review Checklist requires every acceptance scenario to map to at
least one automated test (FR-024 also requires the existing Phase 1/2 suites to keep passing), so test
tasks are not optional here.

**Organization**: Tasks are grouped by user story (from spec.md) to enable independent implementation
and testing of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2, US3)
- File paths are exact and relative to the repository root.

**Before starting**: `docs/phase3b-tasks.md` T301–T304 (Entra ID app registration, delegated
permission grant + admin consent, widened app-role assignability, optional claims, two demo accounts —
see [quickstart.md](./quickstart.md) §1) are manual, portal-side prerequisites outside this codebase.
None of the tasks below require them to have happened yet — the automated test suite never contacts a
real tenant (research.md R5) — but the *manual verification* task at the end (T035) does.

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Add the two new packages and the non-secret configuration shape this feature needs, before
any behavior changes.

- [X] T001 Add `Microsoft.Identity.Web` and `Microsoft.Identity.Web.UI` package references to `src/EntraSample.Events.Web/EntraSample.Events.Web.csproj`
- [X] T002 [P] Add the `AzureAd` config section (`Instance`, `TenantId`, `ClientId`, `CallbackPath`, `SignedOutCallbackPath` — no secret) to `src/EntraSample.Events.Web/appsettings.json` and `appsettings.Development.json`; set `AzureAd:ClientSecret` via `dotnet user-secrets set` (never committed) (FR-319)
- [X] T003 [P] Add the `EventProgramsApi:Scopes` config section (the delegated scopes to request) to `src/EntraSample.Events.Web/appsettings.json`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Wire the OpenID Connect pipeline itself. No user story can be exercised — anonymous or
authenticated — until this phase is done, because nothing yet distinguishes the two.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete.

- [X] T004 [P] Create `src/EntraSample.Events.Web/Authentication/AzureAdOptions.cs` with data annotations matching the `AzureAd` section
- [X] T005 [P] Create `src/EntraSample.Events.Web/Authentication/EventProgramsApiOptions.cs` with data annotations matching the `EventProgramsApi` section
- [X] T006 In `src/EntraSample.Events.Web/Program.cs`, bind both options types with `ValidateOnStart()` so a missing/malformed key fails at startup naming it, not on first request (FR-320) — depends on T004, T005
- [X] T007 In `Program.cs`, add `builder.Services.AddAuthentication(...).AddMicrosoftIdentityWebApp(...)` bound to the `AzureAd` section, with `.EnableTokenAcquisitionToCallDownstreamApi(EventProgramsApiOptions.Scopes)` and `.AddInMemoryTokenCaches()` (FR-301, FR-307, FR-310) — depends on T006
- [X] T008 In `Program.cs`, add `.AddMicrosoftIdentityUI()` to the MVC builder and `AddRazorPages()` / `MapRazorPages()`, so the framework's sign-in and sign-out endpoints resolve without a hand-written account controller (FR-302)
- [X] T009 In `Program.cs`, insert `app.UseAuthentication()` immediately before `app.UseAuthorization()`, both before `app.MapDefaultControllerRoute()` / `MapRazorPages()`; add `builder.Services.AddHttpContextAccessor()` if not already present
- [X] T010 In `Program.cs` / `AzureAdOptions`, configure `SignedOutCallbackPath` and the front-channel logout registration so sign-out ends the Entra ID session as well as the local cookie (FR-303); log the effective redirect URI once at startup so a redirect-URI mismatch is diagnosable in seconds
- [X] T011 [P] Extend `tests/EntraSample.Events.ArchitectureTests/WebLayerRules.cs` with a rule asserting `EntraSample.Events.Services`, `.Data`, and `.Domain` reference no `Microsoft.Identity.*` assembly, mirroring the existing `WebSliceAssemblies_ReferenceNoEfCoreAssembly` pattern (FR-023)
- [X] T012 Run the full existing `EntraSample.Events.ArchitectureTests`, `EntraSample.Events.Web.UnitTests`, and `EntraSample.Events.Web.UiTests` suites unmodified and confirm they are green — this is the regression baseline every later task is measured against (FR-024)

**Checkpoint**: The OpenID Connect pipeline exists and boots cleanly, but every action is still
effectively reachable — nothing is gated yet. User story work can now begin.

---

## Phase 3: User Story 1 - Browse anonymously, sign in to contribute (Priority: P1) 🎯 MVP

**Goal**: Anonymous read access keeps working exactly as before; every write action requires sign-in;
a challenge returns the user to the page they asked for; the API call carries a real bearer token; sign
out ends both sessions and the page is not cached.

**Independent Test**: Load the programme list with no session (200, read-only, Sign-in control). Request
`Create` anonymously (redirect to Entra ID, not an error). Sign in and land back on `Create`, not the
home page. Publish successfully. Sign out and confirm Back does not restore the authenticated page.

### Tests for User Story 1

- [X] T013 [P] [US1] Create `tests/EntraSample.Events.Web.UnitTests/Infrastructure/TestAuthenticationHandler.cs` and extend `tests/EntraSample.Events.Web.UnitTests/Infrastructure/WebAppFixture.cs` with a hook to swap in the test authentication scheme and a stubbed `ITokenAcquisition`, so no test in this suite ever contacts a real tenant
- [X] T014 [US1] In `tests/EntraSample.Events.Web.UnitTests/Controllers/AuthenticationFlowTests.cs` (new), cover: anonymous request to `Index` returns 200 with the Sign-in control and no write controls (Acceptance Scenario 1); anonymous request to `Create` redirects to a challenge, and the return URL round-trips back to `Create` after sign-in (Scenarios 2, 3); a signed-in publish succeeds and the stub handler asserts a bearer `Authorization` header on the outbound API call (Scenario 4, FR-308); sign-out returns to the anonymous view and authenticated responses carry no-store cache headers (Scenario 5, FR-306) — depends on T013

### Implementation for User Story 1

- [X] T015 [US1] In `src/EntraSample.Events.Web/Controllers/EventProgramsController.cs`, add `[AllowAnonymous]` to `Index` and `Details`; add `[Authorize]` to `Create`, `Edit`, `Publish`, `Cancel`/`CancelConfirmed`, `Delete`/`DeleteConfirmed`; add `[AuthorizeForScopes(ScopeKeySection = "EventProgramsApi:Scopes")]` at the controller level so a missing-consent condition re-challenges instead of throwing (FR-004, FR-009)
- [X] T016 [US1] In the same controller (or via a shared attribute/filter), mark authenticated actions non-cacheable (e.g. `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]`) so Back does not resurface a previously rendered authenticated page (FR-306)
- [X] T017 [P] [US1] In `src/EntraSample.Events.Client/Authentication/ApiTokenHandler.cs`, implement `SendAsync` to acquire a delegated access token for the current user via `ITokenAcquisition.GetAccessTokenForUserAsync(scopes)` and set it as the `Authorization: Bearer` header; correct the class's doc comment, which currently says "on-behalf-of flow" — this is a delegated token acquisition, not an OBO exchange (research.md R2) (FR-007, FR-008)
- [X] T018 [US1] Re-run T012's baseline suites plus T013/T014 and confirm all green

**Checkpoint**: User Story 1 is fully functional and independently demonstrable
([quickstart.md](./quickstart.md) §3, steps 1–5).

---

## Phase 4: User Story 2 - See who is signed in (Priority: P2)

**Goal**: A signed-in user's initials appear in the header; hovering or opening the control reveals
display name, account name, and Sign out; an anonymous visitor sees Sign in in the same spot.

**Independent Test**: Sign in with an account carrying given/family name claims → exactly two initials.
Sign in with an account carrying only a display name → non-empty initials (one, for a single-word name).
Hover/open the control → display name, account name, Sign out. Sign out → the same spot shows Sign in.

### Tests for User Story 2

- [X] T019 [P] [US2] Create `tests/EntraSample.Events.Web.UnitTests/Authentication/ClaimsPrincipalExtensionsTests.cs`: every fallback branch of `Initials()`/`AccountName()` — given+family, display-name two-token, display-name single-token, and the never-empty guarantee even for whitespace-only input
- [X] T020 [US2] In `tests/EntraSample.Events.Web.UnitTests/Controllers/AuthenticationFlowTests.cs`, add: a principal with name claims renders exactly two initials; a principal with only a display name renders non-empty initials (Scenarios 1, 2); the header control exposes display name and account name on hover/open with a Sign-out action (Scenario 3); the same header position shows Sign-in when signed out (Scenario 4) — depends on T014, T019

### Implementation for User Story 2

- [X] T021 [P] [US2] Create `src/EntraSample.Events.Web/Authentication/ClaimsPrincipalExtensions.cs` with `Initials()` (fallback ladder: given+family → display name two-token → display name single-token → never empty) and `AccountName()` (FR-011, FR-012, FR-015)
- [X] T022 [US2] Rewrite `src/EntraSample.Events.Web/Views/Shared/_UserNav.cshtml`: signed-out renders a Sign-in link to the Microsoft Identity area; signed-in renders an initials control plus a menu showing display name, account name, and Sign out (FR-013, FR-014) — depends on T021
- [X] T023 [P] [US2] Add avatar styling in `src/EntraSample.Events.Web/wwwroot/css/site.css` — circular, fixed size, legible at a glance

**Checkpoint**: User Story 2 is fully functional independently of User Story 3
([quickstart.md](./quickstart.md) §3, step 3).

---

## Phase 5: User Story 3 - Clear boundaries when permission or session is missing (Priority: P3)

**Goal**: A read-only signed-in user sees the programme list normally but is refused, clearly and in
place, when attempting to publish. Expired sessions and missing consent re-challenge instead of erroring.

**Independent Test**: Sign in as the read-only demo account and attempt Publish — confirm an in-app
message on the same page with no data loss. Simulate an expired session and request a protected page —
confirm a re-challenge. Simulate missing consent — confirm a re-challenge, not a 500. Simulate a 401 from
the API — confirm a re-challenge.

### Tests for User Story 3

- [X] T024 [P] [US3] Create `tests/EntraSample.Events.Web.UnitTests/Security/ClaimsUserPermissionsTests.cs`: the `roles` claim → `CanEdit`/`CanPublish`/`CanDelete` mapping from data-model.md, including the case where `roles` is absent entirely
- [X] T025 [P] [US3] Extend `tests/EntraSample.Events.Web.UnitTests/Infrastructure/ApiResultExtensionsTests.cs`: a `Forbidden` result with `onForbidden` supplied invokes it (message + preserved model state); without it, the existing `AccessDenied`/403 default still applies unchanged
- [X] T026 [US3] In `tests/EntraSample.Events.Web.UnitTests/Controllers/AuthenticationFlowTests.cs`, add: a read-only signed-in user's Publish attempt is refused with the in-app permission message on the same page, form values intact (Acceptance Scenario 1, FR-317); a stubbed 401 triggers a re-challenge (Scenario 4, FR-316); an expired session on a protected page re-challenges rather than failing inside the API call (Scenario 2); a missing-consent condition re-challenges rather than producing a 500 (Scenario 3) — depends on T014, T020, T024, T025

### Implementation for User Story 3

- [X] T027 [P] [US3] Create `src/EntraSample.Events.Web/Security/ClaimsUserPermissions.cs`: reads the API access token's `roles` claim (research.md R1) and computes `CanEdit` (`Write` OR `Cancel`), `CanPublish` (`Publish`), `CanDelete` (`Write`), `DisplayName` — mirroring the Services-layer mapping in `specs/003-api-entra-id/data-model.md`
- [X] T028 [US3] In `src/EntraSample.Events.Web/Modules/WebModule.cs`, register `ClaimsUserPermissions` in place of `AllowAllUserPermissions` — depends on T027
- [X] T029 [P] [US3] In `src/EntraSample.Events.Web/Infrastructure/ApiResultExtensions.cs`, add the optional `onForbidden` parameter to `ToActionResult` per [contracts/forbidden-handling.md](./contracts/forbidden-handling.md)
- [X] T030 [US3] In `EventProgramsController.cs`, pass `onForbidden` from `Create`/`Edit`/`Publish`/`Cancel`(`Confirmed`)/`Delete`(`Confirmed`) so a 403 redisplays the current page with a "not permitted for your account" message and preserved input (FR-317) — depends on T029; touches the same file as T015/T016, so do it after those
- [X] T031 [US3] Map a 401 from the API to a re-challenge in the appropriate response/exception handling path (FR-316)

**Checkpoint**: All three user stories are independently functional
([quickstart.md](./quickstart.md) §3, step 6; §1 for the read-only demo account).

---

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T032 [P] Update the root `README.md`: a Phase 3b section, the note that a tenant is now required from this phase on, the pre-Phase-3 tag for readers without one, and the in-memory token cache caveat naming `AddDistributedTokenCaches` as the production swap (FR-010)
- [X] T033 [P] Add XML doc comments to `ClaimsPrincipalExtensions`, `ClaimsUserPermissions`, `AzureAdOptions`, and `EventProgramsApiOptions`, each stating its layer and why it lives in `Web` (Constitution Article IX)
- [X] T034 Run `dotnet build` with warnings as errors, then every test suite — `ArchitectureTests`, `Web.UnitTests`, `Web.UiTests`, and the pre-existing Phase 1/2/3a suites — and confirm all green (FR-024)
- [ ] T035 Manual: walk [quickstart.md](./quickstart.md) §1–§3 end to end against a real Entra ID tenant with both demo accounts — this is the only coverage for Acceptance Scenarios 6 (identity on hover, live tenant), 9 (real sign-out), 10 (real session expiry), and 11 (real incremental consent), none of which the automated suite exercises against a tenant (research.md R5)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — can start immediately.
- **Foundational (Phase 2)**: Depends on Setup (needs the packages and config sections) — **BLOCKS all
  user stories**.
- **User Stories (Phase 3–5)**: All depend on Foundational completion (T001–T012).
  - US1 has no dependency on US2 or US3.
  - US2 depends on `AuthenticationFlowTests.cs` existing from US1 (T014) only because its tests extend
    the same file; its implementation (`ClaimsPrincipalExtensions`, `_UserNav`) has no code dependency on
    US1's implementation tasks.
  - US3's `ClaimsUserPermissions`/`onForbidden` work has no code dependency on US1 or US2's
    implementation; its tests extend the same shared test file, which is why it is sequenced last.
- **Polish (Phase 6)**: Depends on all three user stories being complete.

### Parallel Opportunities

- T002, T003 (Setup) — different files.
- T004, T005 (Foundational) — different new files.
- T011 (architecture test) can run in parallel with T006–T010 (`Program.cs` changes) — different files.
- T013 (test infra) can start as soon as Foundational is done, in parallel with T015–T017 (controller
  and handler changes) — different files.
- T017 (`ApiTokenHandler.cs`) is parallel with T015/T016 (`EventProgramsController.cs`) — different
  files, both in US1.
- T019, T021, T023 (US2) are each in their own file and can proceed in parallel once Foundational and
  T013 (test infra) exist.
- T024, T027, T029 (US3) are each in their own new/extended file and can proceed in parallel once
  Foundational is done; T026 (shared test file) and T028/T030 (depend on T027/T029) come after.
- T032, T033 (Polish) — different files, no dependencies on each other.

---

## Parallel Example: User Story 1

```bash
# Once Foundational (Phase 2) is done, these can run together:
Task: "Create TestAuthenticationHandler + extend WebAppFixture in tests/EntraSample.Events.Web.UnitTests/Infrastructure/"
Task: "Implement ApiTokenHandler.SendAsync in src/EntraSample.Events.Client/Authentication/ApiTokenHandler.cs"

# T015/T016 (same file, EventProgramsController.cs) must be sequential with each other,
# but can proceed alongside the two tasks above.
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup.
2. Complete Phase 2: Foundational (critical — blocks everything).
3. Complete Phase 3: User Story 1.
4. **Stop and validate**: anonymous browse, challenge + return URL, authenticated publish, sign-out —
   all manually confirmable per [quickstart.md](./quickstart.md) §3 steps 1–5, once the manual Entra ID
   setup (§1) is done.
5. This is the smallest slice that makes the site usable again post-Phase-3a — worth demoing on its own.

### Incremental Delivery

1. Setup + Foundational → pipeline boots, nothing gated yet.
2. Add User Story 1 → the core value: anonymous stays anonymous, writes require sign-in. Demo-able.
3. Add User Story 2 → identity becomes visible; makes the sign-in transition legible to an audience.
4. Add User Story 3 → permission boundaries and session/consent edge cases are handled gracefully.
5. Polish → README, doc comments, full regression, the one manual tenant walkthrough.

### Notes

- [P] tasks touch different files and have no completed-task dependency between them.
- Every controller-file task (T015, T016, T030) is intentionally sequential with the others in that same
  list, since they all edit `EventProgramsController.cs`.
- Commit after each checkpoint (end of Phase 2, 3, 4, 5) rather than after every individual task, so each
  commit leaves the test suite green — matching Constitution Article X.
