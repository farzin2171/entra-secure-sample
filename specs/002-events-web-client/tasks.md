# Tasks: Event Programs Web Client

**Input**: Design documents from `/specs/002-events-web-client/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, `docs/phase2-tasks.md` (draft source)

**Tests**: Included — the constitution (Article VI) and the phase gate demand them: architecture
tests gate the build, and the twelve acceptance scenarios must pass as Playwright tests.

**Organization**: Grouped by user story so each story is an independently testable increment.
Task numbering starts at T101, continuing from Phase 1 (`001-events-api`) so task references
stay unambiguous across the repo. Where this list corrects the draft in `docs/phase2-tasks.md`
(cancel confirmation as a page, not a modal — FR-121; the fifth DTO; the Domain-coupled mapper),
this file is canonical.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Which user story the task belongs to (US1–US5)

---

## Phase 1: Setup — constitution + Contracts extraction

**Purpose**: Ratify the architecture change and extract the shared wire format. Refactor of
Phase 1 with **no behaviour change** — the wire format stays byte-identical.

- [x] T101 Append the Article I addendum to `.specify/memory/constitution.md`, bump to 1.1.0, add the amendment-log row *(completed during `/speckit-plan`, 2026-08-10 — verified: header reads v1.1.0, addendum at "Article I, addendum — Shared Contracts", amendment-log row present)*
- [x] T102 Create project `src/EntraSample.Events.Contracts/EntraSample.Events.Contracts.csproj`: `<TargetFramework>net10.0</TargetFramework>`, `<Nullable>enable</Nullable>`, `<GenerateDocumentationFile>true</GenerateDocumentationFile>`, **zero** `PackageReference`/`ProjectReference` items (architecture test T107 will enforce this); register with `dotnet sln EntraSample.sln add src/EntraSample.Events.Contracts`
- [x] T103 Move the five DTO files `CreateEventProgramRequest.cs`, `UpdateEventProgramRequest.cs`, `ListEventProgramsRequest.cs`, `EventProgramResponse.cs`, `PagedResponse.cs` from `src/EntraSample.Events.Api/Contracts/` to `src/EntraSample.Events.Contracts/` (`git mv`, then change namespace `EntraSample.Events.Api.Contracts` → `EntraSample.Events.Contracts` in each; delete the now-empty `Api/Contracts/` folder). Add `src/EntraSample.Events.Contracts/EventProgramStatusDto.cs`: members `Draft`/`Published`/`Cancelled` carrying `[JsonConverter(typeof(JsonStringEnumConverter<EventProgramStatusDto>))]` and `[JsonStringEnumMemberName("draft")]` etc. — the **identical** converter pattern as `src/EntraSample.Events.Domain/Enums/EventProgramStatus.cs`, so the wire format stays byte-identical. In `EventProgramResponse.cs`: change the `Status` parameter type to `EventProgramStatusDto`, delete the `FromDomain` factory and both `EntraSample.Events.Domain.*` usings (Contracts must not reference Domain — data-model.md §1)
- [x] T104 Add `<ProjectReference Include="../EntraSample.Events.Contracts/EntraSample.Events.Contracts.csproj" />` to `src/EntraSample.Events.Api/EntraSample.Events.Api.csproj`; update `using EntraSample.Events.Api.Contracts` → `using EntraSample.Events.Contracts` in the four consumers: `Controllers/EventProgramsController.cs`, `Validation/CreateEventProgramRequestValidator.cs`, `Validation/UpdateEventProgramRequestValidator.cs`, `Validation/ListEventProgramsRequestValidator.cs`. Create `src/EntraSample.Events.Api/Mapping/EventProgramResponseMapper.cs` (static class, `ToResponse(EventProgram)` + `ToDto(EventProgramStatus)` — a `switch` expression over the three members, no casts, so a new domain status is a compile error not a silent misdraw); replace the three `EventProgramResponse.FromDomain(...)` call sites in `Controllers/EventProgramsController.cs` (lines ~49, ~68, ~93) with the mapper. JSON output must remain byte-identical (enum casing via T103's converter attributes; record property order unchanged)
- [x] T105 Run `dotnet build EntraSample.sln` then `dotnet test EntraSample.sln`. All Phase 1 suites (`UnitTests`, `IntegrationTests`, `ArchitectureTests`) must pass **unchanged** — no test file currently references the old `EntraSample.Events.Api.Contracts` namespace (verified 2026-08-10), so the expected test-file diff is zero. If any test needs editing beyond a `using` statement, the extraction changed behaviour: stop and find out why before proceeding to Phase 2

**Checkpoint**: Phase 1 API builds and all its tests are green with the shared Contracts assembly.

---

## Phase 2: Foundational — guardrails, client library, web shell

**Purpose**: Everything every story depends on. **No user story work until this phase is done.**

### Architecture guardrails (write before the code they constrain)

- [x] T106 [P] Architecture test in `tests/EntraSample.Events.ArchitectureTests/WebLayerRules.cs`: `EntraSample.Events.Web` references none of `Api`, `Services`, `Data`, `Domain`
- [x] T107 [P] Architecture test in `tests/EntraSample.Events.ArchitectureTests/ContractsRules.cs`: `EntraSample.Events.Contracts` has zero project references and no type carries a method body beyond property accessors
- [x] T108 [P] Architecture test in `tests/EntraSample.Events.ArchitectureTests/WebLayerRules.cs`: no type in `Web` or `Client` references `ApplicationDbContext` or any EF Core type
- [x] T109 [P] Architecture test in `tests/EntraSample.Events.ArchitectureTests/ContractsRules.cs`: `Contracts` is referenced only by `Api` and `Client`

### Client library (`EntraSample.Events.Client`)

- [x] T110 Create `src/EntraSample.Events.Client/EntraSample.Events.Client.csproj` (`net10.0`), referencing `Contracts` and package `Microsoft.Extensions.Http.Resilience`; add to solution
- [x] T111 `src/EntraSample.Events.Client/ApiResult.cs`: `ApiResult` and `ApiResult<T>` with the closed outcome set — success, validation failure (field→messages dictionary), not found, conflict (message), forbidden, unavailable (data-model.md §2)
- [x] T112 `src/EntraSample.Events.Client/IEventProgramApiClient.cs` exactly per [contracts/event-program-api-client.md](contracts/event-program-api-client.md) (7 methods, all taking `CancellationToken`)
- [x] T113 Create `tests/EntraSample.Events.Web.UnitTests/` project; add unit tests in `Client/EventProgramApiClientTests.cs` against a stubbed `HttpMessageHandler`: one test per status the API can return (200, 201, 204, 400, 403, 404, 409, 500) plus timeout and connection-refused, asserting the correct `ApiResult` outcome each time — write first, watch them fail
- [x] T114 `src/EntraSample.Events.Client/EventProgramApiClient.cs`: implement the interface; parse `ProblemDetails`/`ValidationProblemDetails`; never let an `HttpRequestException` (or status code, or raw body) escape the client (FR-116); make T113 pass
- [x] T115 [P] `src/EntraSample.Events.Client/Authentication/ApiTokenHandler.cs`: `DelegatingHandler` calling `base.SendAsync` only; XML doc comment stating it is the Phase 3 token-acquisition attachment point
- [x] T116 `src/EntraSample.Events.Client/ServiceCollectionExtensions.cs`: `AddEventProgramApiClient(IConfiguration)` — typed client, base address from `EventsApi:BaseUrl`, `ApiTokenHandler` in the pipeline, standard resilience handler (~5s total timeout, research R5)
- [x] T117 [P] In `ServiceCollectionExtensions`, fail fast at startup with a clear message if `EventsApi:BaseUrl` is missing or not an absolute URI (FR-118); unit-test both failure modes in `tests/EntraSample.Events.Web.UnitTests/Client/ServiceCollectionExtensionsTests.cs`

### Web application shell (`EntraSample.Events.Web`)

- [x] T118 Create `src/EntraSample.Events.Web/EntraSample.Events.Web.csproj` (MVC, no individual accounts), referencing `Client` and `Contracts` only; add Autofac; add to solution
- [x] T119 `src/EntraSample.Events.Web/Program.cs`: Autofac host, `AddEventProgramApiClient(config)`, MVC with global anti-forgery token validation (`AutoValidateAntiforgeryTokenAttribute`, FR-117), status-code-pages re-execution, production exception handler (FR-116)
- [x] T120 `src/EntraSample.Events.Web/Security/IUserPermissions.cs` (`CanEdit`/`CanPublish`/`CanDelete`/`DisplayName`) + `AllowAllUserPermissions.cs` (all true, "Guest"); register in `src/EntraSample.Events.Web/Modules/WebModule.cs`; expose to views via `@inject` in `Views/_ViewImports.cshtml`
- [x] T121 `Views/Shared/_Layout.cshtml` with Bootstrap 5 from a local copy in `wwwroot/lib/bootstrap/` (no build step, no CDN dependency), responsive nav (FR-119), and `Views/Shared/_UserNav.cshtml` partial rendering `Permissions.DisplayName` or a "Not signed in" placeholder (FR-120)
- [x] T122 [P] `Views/Shared/_Alerts.cshtml` partial rendering one-shot success/warning messages from `TempData`, plus `WithSuccess`/`WithWarning` redirect extension helpers in `src/EntraSample.Events.Web/Infrastructure/FlashExtensions.cs` (FR-114)
- [x] T123 [P] `Views/Shared/NotFound.cshtml` (link back to catalogue), `Views/Shared/ServiceUnavailable.cshtml` (retry link), `Views/Shared/Error.cshtml`; none may render exception detail (FR-115, FR-116)

**Checkpoint**: Both projects build; client fully unit-tested against stubs; architecture tests
green; the web app serves a layout page. User stories can now proceed — in parallel if staffed.

---

## Phase 3: User Story 1 — Browse and find programs (Priority: P1) 🎯 MVP

**Goal**: The catalogue: list with badges, paging, status filter, text search, all reflected in
the address bar so views are shareable (FR-101–FR-105).

**Independent Test**: With the API running (seeded), open the home page: list, page, filter,
search, copy the URL into a private window and see the same view. No create/edit needed.

- [x] T124 [P] [US1] `src/EntraSample.Events.Web/Models/CatalogueQuery.cs`: bind `status`, `search`, `page`, `pageSize` from the query string with the defaults and rules of data-model.md §3 (invalid status → null; page < 1 → 1; pageSize default 20, no UI control)
- [x] T125 [P] [US1] Unit tests in `tests/EntraSample.Events.Web.UnitTests/Models/CatalogueQueryTests.cs`: query-string round-trip is lossless, defaults applied, invalid values normalised (FR-105)
- [x] T126 [US1] `src/EntraSample.Events.Web/Models/EventProgramListViewModel.cs` with paging metadata and derived `IsFiltered` (distinguishes "no programs at all" from "filter matched nothing")
- [x] T127 [US1] `src/EntraSample.Events.Web/Controllers/EventProgramsController.cs`: `Index` GET action calling `SearchAsync`, switching the `ApiResult` (success → view; unavailable → `ServiceUnavailable` view), routed at `/` and `/event-programs` per [contracts/web-routes.md](contracts/web-routes.md)
- [x] T128 [US1] `Views/EventPrograms/Index.cshtml`: table with title, dates, location, capacity; `Views/Shared/_StatusBadge.cshtml` partial (badge per status, not colour-alone); filter + search form preserving each other's values; `Views/Shared/_Pager.cshtml` partial emitting the full `CatalogueQuery` in every link (FR-101–FR-105)
- [x] T129 [P] [US1] Two distinct empty states in `Index.cshtml`: catalogue genuinely empty → invite creating the first program; filter/search matched nothing → offer to clear the filter (spec edge cases)
- [x] T130 [US1] `tests/EntraSample.Events.Web.UnitTests/Infrastructure/WebAppFixture.cs`: `WebApplicationFactory` fixture replacing the typed client's primary handler with a scripted stub so web tests never require the API process
- [x] T131 [US1] Integration tests in `tests/EntraSample.Events.Web.UnitTests/Controllers/IndexTests.cs`: seeded page renders ordered list; page 2 link carries filter+search; beyond-last-page → empty state with usable pager; stubbed failure → `ServiceUnavailable` page with no exception detail (scenarios US1-1…US1-5)

**Checkpoint**: The catalogue is a working, shareable, read-only window onto the programme — the MVP.

---

## Phase 4: User Story 2 — View a program's details (Priority: P2)

**Goal**: Full details of one program with only the actions legal for its status (FR-106, FR-109).

**Independent Test**: Open seeded programs of each status; verify fields and the exact action
set per the legality table (data-model.md §3); open a bogus id → not-found page.

- [x] T132 [P] [US2] `src/EntraSample.Events.Web/Models/EventProgramDetailsViewModel.cs`: `CanEdit`/`CanPublish`/`CanCancel`/`CanDelete` computed from status **and** `IUserPermissions` as two separate clauses (research R8) — views must not re-derive status rules inline
- [x] T133 [US2] `Details` GET action in `EventProgramsController.cs` at `/event-programs/{id}`: `GetByIdAsync`, switch success → view, notFound → `NotFound` view, unavailable → `ServiceUnavailable`
- [x] T134 [US2] `Views/EventPrograms/Details.cshtml`: all fields, status badge, action buttons/forms each guarded by both a status check and a `Permissions` check; cancelled program shows delete only (FR-106, FR-109, spec edge case)
- [x] T135 [US2] Integration tests in `tests/EntraSample.Events.Web.UnitTests/Controllers/DetailsTests.cs`: per-status action visibility (draft/published/cancelled), unknown id → not-found page with catalogue link (scenarios US2-1, US2-2)

**Checkpoint**: Browsing and inspecting work end-to-end; every state-changing story now has its launchpad.

---

## Phase 5: User Story 3 — Create a program (Priority: P2)

**Goal**: Create form with field-anchored validation feedback, preserved input, and a success
message naming the program (FR-107, FR-111, FR-112, FR-114).

**Independent Test**: Submit valid input → catalogue + named confirmation. Submit end-before-start
→ form redisplayed, input intact, message on the date fields. Works with JavaScript disabled.

- [x] T136 [US3] `src/EntraSample.Events.Web/Models/EventProgramFormViewModel.cs` with data annotations mirroring the API's rules and property names matching the DTOs; unit tests in `tests/EntraSample.Events.Web.UnitTests/Models/FormViewModelMappingTests.cs` asserting view-model ↔ DTO name alignment in both directions so `ModelState` keys resolve (plan, Validation strategy)
- [x] T137 [US3] `src/EntraSample.Events.Web/Infrastructure/ApiResultExtensions.cs`: central `ApiResult` → `IActionResult` translation per the switch in plan.md — including copying the validation errors dictionary into `ModelState` by key (FR-112) and the currently unreachable `IsForbidden` → `AccessDenied` arm; unit-test the ModelState copy
- [x] T138 [US3] `Create` GET/POST actions in `EventProgramsController.cs`: GET renders empty form; POST maps view model → `CreateEventProgramRequest`, calls `CreateAsync`, success → 303 to `Index` with success flash naming the title, validation → redisplay with input preserved (PRG, anti-forgery)
- [x] T139 [US3] `Views/EventPrograms/Create.cshtml` + shared `Views/EventPrograms/_Editor.cshtml` partial (tag helpers, validation summaries per field); jQuery unobtrusive validation wired as progressive enhancement only — the form is a plain POST and fully functional without it (FR-111, FR-121)
- [x] T140 [US3] Integration tests in `tests/EntraSample.Events.Web.UnitTests/Controllers/CreateTests.cs`: 201 → redirect + flash names program; 400 → form redisplayed, `ModelState` carries field errors, submitted values intact; POST without anti-forgery token → rejected (scenarios US3-1, US3-2; edge case "form submitted twice")

**Checkpoint**: Coordinators can populate the catalogue; the validation feedback pattern all later forms reuse is proven.

---

## Phase 6: User Story 4 — Edit a program (Priority: P3)

**Goal**: Edit any non-cancelled program; changes reflected with confirmation (FR-108).

**Independent Test**: Edit a draft's venue → catalogue shows it + confirmation. Attempt the edit
route on a cancelled program → no form, warning instead.

- [x] T141 [US4] `Edit` GET/POST actions in `EventProgramsController.cs`: GET loads program, cancelled → 303 to `Details` with warning (FR-108); POST maps to `UpdateEventProgramRequest`, calls `UpdateAsync`, switches all arms (204 → flash; 400 → redisplay; 404 → not-found; 409 → 303 to `Details` with plain-language warning, FR-113)
- [x] T142 [US4] `Views/EventPrograms/Edit.cshtml` reusing `_Editor.cshtml`, pre-populated (FR-108)
- [x] T143 [US4] Integration tests in `tests/EntraSample.Events.Web.UnitTests/Controllers/EditTests.cs`: 204 → catalogue reflects change + confirmation; 400 → field-anchored redisplay; 409 → details with readable status message; cancelled program never gets a form (scenario US4-1)

**Checkpoint**: The catalogue is maintainable, not just populatable.

---

## Phase 7: User Story 5 — Publish, cancel, and delete (Priority: P3)

**Goal**: Full lifecycle with explicit confirmation for irreversible actions and readable
rejections for illegal transitions (FR-109, FR-110, FR-113).

**Independent Test**: Publish a draft (badge flips); cancel a published program via its
confirmation page (badge flips, edit disappears); delete via its confirmation page (gone +
confirmation); race a transition from a second tab → plain-language conflict message. All with
JavaScript disabled.

- [x] T144 [US5] `Publish` (POST), `Cancel` (GET confirm + POST), `Delete` (GET confirm + POST) actions in `EventProgramsController.cs` per [contracts/web-routes.md](contracts/web-routes.md); every POST anti-forgery-validated; 409 → 303 to `Details` with the conflict message (FR-113); delete 404 → catalogue with warning (already gone — treat as done)
- [x] T145 [US5] `Views/EventPrograms/Cancel.cshtml` and `Views/EventPrograms/Delete.cshtml`: dedicated server-rendered confirmation pages stating the action cannot be undone (FR-110, FR-121 — **corrects draft T134**: no modal on the critical path; a JS dialog may enhance, never replace)
- [x] T146 [US5] Integration tests in `tests/EntraSample.Events.Web.UnitTests/Controllers/LifecycleTests.cs`: publish 204 → flash + badge source updated; cancel/delete require the confirmation POST; 409 on publish → details with plain-language message; anti-forgery enforced on all three (scenarios US5-1…US5-4)

**Checkpoint**: All five stories function independently; every acceptance scenario is coverable in a browser.

---

## Phase 8: Polish & Cross-Cutting

**Purpose**: Browser-level proof, developer experience, documentation, final gate.

- [x] T147 Create `tests/EntraSample.Events.Web.UiTests/` (Playwright, xUnit) excluded from the default `dotnet test` run via solution filter or category trait; document the opt-in command (Article IX, research R10)
- [x] T148 One Playwright test per acceptance scenario 1–12 in `tests/EntraSample.Events.Web.UiTests/AcceptanceScenarios.cs`, run against the real API + Web processes; run the core flows (create, edit, publish, cancel, delete) with JavaScript disabled (FR-121)
- [x] T149 [P] Playwright edge-case tests in `tests/EntraSample.Events.Web.UiTests/EdgeCases.cs`: API stopped → service-unavailable page with retry; stale identifier → not-found; page past the last → usable empty state; cancelled program hides edit and publish
- [x] T150 Solution launch profile starting API on `https://localhost:7001` and Web on `https://localhost:7002` (`EventsApi:BaseUrl` in `src/EntraSample.Events.Web/appsettings.Development.json`); two-terminal fallback documented in `README.md` (plan, Running both projects)
- [x] T151 [P] Update root `README.md`: Phase 2 section, layer diagram including `Contracts` and `Client`, the warning that sharing `Contracts` suits a single repo and not independently deployed services, the InMemory reset note, and the Playwright opt-in command
- [x] T152 [P] XML doc comments on every public type in `Contracts`, `Client`, and `Web`, stating layer and architectural role (Article IX)
- [x] T153 Final gate: `dotnet build` with warnings-as-errors; `dotnet test` (unit + integration + architecture, all green); Playwright suite green; verify zero `[Authorize]` attributes, zero `Microsoft.Identity.*`/Entra packages, zero tenant or client IDs anywhere in the solution (phase gate)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: T101 done; T102 → T103 → T104 → T105 strictly sequential (each builds on the previous)
- **Foundational (Phase 2)**: needs Phase 1 (T105 green). Internally: T106–T109 parallel and immediate; T110 → T111/T112 → T113 → T114; T115 parallel after T110; T116 needs T112+T115; T117 after T116; T118 → T119 → T120–T123 (T122, T123 parallel)
- **User Stories (Phases 3–7)**: all need Phase 2 complete. US1 (P1) first as MVP; US2–US5 can then proceed in priority order, or in parallel if staffed — they touch the same controller file, so parallel work needs coordination on `EventProgramsController.cs`
- **Polish (Phase 8)**: T147–T149 need all stories; T150–T152 can start any time after Phase 2; T153 is last

### Story Dependencies

- **US1**: none beyond Foundational. Delivers the MVP.
- **US2**: independent of US1 (navigates from it, but testable by direct URL).
- **US3**: independent; establishes `_Editor.cshtml` and `ApiResultExtensions` (T137) that US4 reuses.
- **US4**: reuses T136/T137/T139 outputs from US3 — sequence after US3, or accept building the editor partial first.
- **US5**: independent of US3/US4 (needs only Details from US2 as its launchpad; testable by direct URL regardless).

### Parallel Opportunities

- T106–T109 (four architecture rule files/classes) — all [P]
- T113 test-writing alongside T115 handler
- T122, T123 (distinct view files) — [P] after T119
- T124+T125 (model + its tests) parallel with T126
- T129 empty states parallel with T130 fixture
- With two developers after Phase 2: A takes US1→US2, B takes US3→US4, whoever frees first takes US5 (coordinate on the controller file)
- T149, T151, T152 parallel at the end

---

## Implementation Strategy

### MVP First

1. Phases 1–2 (setup + foundational) — the extraction must leave Phase 1 tests untouched and green (T105 is a hard gate)
2. Phase 3 (US1) → **stop and validate**: run both projects, browse, filter, search, share a URL
3. Demo-able at this point as a read-only catalogue

### Incremental Delivery

Each story phase ends in a checkpoint that is independently demonstrable through the browser.
Ship order US1 → US2 → US3 → US4 → US5 matches priority and reuse (US4 leans on US3's editor
partial). Playwright proof (T148) lands once at the end because it exercises all stories against
the real processes — the per-story integration tests (stubbed API) are the fast feedback loop.

### Definition of Done (phase gate)

- [x] T101–T153 complete
- [ ] Constitution at v1.1.0 with the addendum committed *(file is at v1.1.0 in the working tree; awaiting the feature commit)*
- [x] Phase 1 tests still pass unmodified after the Contracts extraction
- [x] Architecture tests T106–T109 pass
- [x] All twelve acceptance scenarios pass as Playwright tests (core flows also with JavaScript disabled)
- [x] Both applications start from the solution launch profile (`EntraSample.slnLaunch`; verified as processes by the UI suite)
- [x] Zero `[Authorize]` attributes, zero `Microsoft.Identity.*` packages, zero tenant or client IDs anywhere in the solution (verified 2026-08-10)
