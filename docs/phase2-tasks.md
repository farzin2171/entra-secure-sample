# Tasks: Event Programs Web Client

**Feature**: `002-events-mvc-client` | **Plan**: `phase2-plan.md`

`[P]` = parallelisable with the task above it. Numbering continues from Phase 1 to keep task
references unambiguous across the repo.

## Constitution

- **T101** Append the Article I addendum from `phase2-plan.md` to `constitution.md`, bump to
  1.1.0, add the amendment-log row. Commit separately from any code.

## Contracts extraction (refactor Phase 1 — no behaviour change)

- **T102** Create `EntraSample.Events.Contracts` targeting `net10.0` with no package or project
  references.
- **T103** Move `CreateEventProgramRequest`, `UpdateEventProgramRequest`, `EventProgramResponse`,
  `PagedResponse<T>` from `Api/Contracts` into it. Add `EventProgramStatusDto` mirroring the
  domain enum — Contracts must not reference `Domain`.
- **T104** Reference `Contracts` from `Api`. Fix namespaces. Map `EventProgramStatus` ↔
  `EventProgramStatusDto` in the Services mapping layer.
- **T105** Run the Phase 1 test suites. All must still pass, unchanged. If any integration test
  needed editing beyond a `using` statement, the extraction changed behaviour — stop and find out
  why.

## Architecture guardrails (write before the code)

- **T106** Assert `EntraSample.Events.Web` references none of `Api`, `Services`, `Data`, `Domain`.
- **T107** Assert `EntraSample.Events.Contracts` has zero project references and no type in it
  carries a method body beyond property accessors.
- **T108** Assert no type in `Web` or `Client` references `ApplicationDbContext` or any EF Core
  type.
- **T109** [P] Extend the Phase 1 suite: assert `Contracts` is referenced only by `Api` and
  `Client`.

## Client library

- **T110** Create `EntraSample.Events.Client`; reference `Contracts`; add
  `Microsoft.Extensions.Http.Resilience`.
- **T111** `ApiResult` and `ApiResult<T>` with outcomes: success, validation failure (carrying a
  field→messages dictionary), not found, conflict (carrying a message), forbidden, unavailable.
- **T112** `IEventProgramApiClient` per the interface in `phase2-plan.md`.
- **T113** Unit tests for `EventProgramApiClient` against a stubbed `HttpMessageHandler`: one test
  per status code the API can return (200, 201, 204, 400, 403, 404, 409, 500) plus timeout and
  connection-refused, asserting the correct `ApiResult` outcome each time.
- **T114** `EventProgramApiClient` implementation. Parse `ProblemDetails` and
  `ValidationProblemDetails`; never let an `HttpRequestException` escape the client. Make T113 pass.
- **T115** `ApiTokenHandler` deriving from `DelegatingHandler`, calling `base.SendAsync` only.
  XML doc comment stating it is the Phase 3 attachment point.
- **T116** `AddEventProgramApiClient(IConfiguration)` extension: typed client, base address from
  `EventsApi:BaseUrl`, standard resilience handler, `ApiTokenHandler` in the pipeline.
- **T117** [P] Fail fast at startup with a clear message if `EventsApi:BaseUrl` is missing or not
  an absolute URI (FR-118).

## Web application shell

- **T118** Create `EntraSample.Events.Web` (MVC, no individual accounts); reference `Client` and
  `Contracts`; add Autofac.
- **T119** `Program.cs`: Autofac host, `AddEventProgramApiClient`, MVC with global anti-forgery
  token validation (FR-117), status-code-pages re-execution, production exception handler.
- **T120** `IUserPermissions` and `AllowAllUserPermissions`; register in `WebModule`; make it
  available to views via `@inject` in `_ViewImports.cshtml`.
- **T121** `_Layout.cshtml` with Bootstrap 5 from a local copy, responsive nav, and a
  `_UserNav.cshtml` partial rendering `Permissions.DisplayName` or a "Not signed in" placeholder
  (FR-119, FR-120).
- **T122** [P] `_Alerts.cshtml` partial rendering success/warning/error messages from `TempData`,
  plus `WithSuccess`/`WithWarning` extension helpers (FR-114).
- **T123** [P] `NotFound.cshtml`, `ServiceUnavailable.cshtml` (with a retry link), and
  `Error.cshtml`. None may render exception detail (FR-115, FR-116).

## View models and mapping

- **T124** `EventProgramFormViewModel` with data annotations mirroring the API's rules, and
  property names matching the DTOs. Unit-test the view-model → DTO mapping in both directions,
  asserting name alignment so `ModelState` keys resolve (see plan, Validation strategy).
- **T125** [P] `CatalogueQuery` binding `status`, `search`, `page`, `pageSize` from the query
  string with sane defaults (FR-105).
- **T126** [P] `EventProgramListViewModel` and `EventProgramDetailsViewModel`, each exposing the
  legal actions for the program's status as computed properties — views must not re-derive status
  rules inline.

## Controller and views

- **T127** `EventProgramsController` with `Index`, `Details`, `Create` (GET/POST), `Edit`
  (GET/POST), `Publish` (POST), `Cancel` (POST), `Delete` (GET confirm / POST). All POSTs carry
  anti-forgery validation.
- **T128** Central `ApiResult` → `IActionResult` translation per the switch in `phase2-plan.md`,
  including the currently unreachable `IsForbidden` arm.
- **T129** On a validation failure, copy the errors dictionary into `ModelState` by key and
  redisplay the form with the submitted values intact (FR-112).
- **T130** `Index.cshtml`: table of programs, `_StatusBadge` partial, status filter and search
  form preserving each other's values, `_Pager` partial (FR-101 – FR-105).
- **T131** [P] Two distinct empty states — no programs at all vs. filter matched nothing, the
  latter offering to clear the filter.
- **T132** `Details.cshtml` showing all fields and offering only the actions legal for the status,
  each guarded by both a status check and a `Permissions` check (FR-106, FR-109).
- **T133** [P] `Create.cshtml` and `Edit.cshtml` sharing an editor partial, with jQuery unobtrusive
  validation wired (FR-107, FR-108, FR-111).
- **T134** [P] `Delete.cshtml` confirmation page; cancel confirmed via a modal on the details page
  (FR-110).

## Integration and UI tests

- **T135** `WebApplicationFactory` fixture that replaces the typed client's primary handler with a
  scripted stub, so web tests never require the API process.
- **T136** Controller-level tests for every `ApiResult` outcome: correct view or redirect, correct
  `TempData` message, correct `ModelState` population.
- **T137** Create `EntraSample.Events.Web.UiTests` (Playwright), excluded from the default
  `dotnet test` run via a solution filter or trait.
- **T138** One Playwright test per acceptance scenario 1–12 in `phase2-spec.md`, run against the
  real API process.
- **T139** [P] Playwright tests for the edge cases: API unreachable, stale identifier, page past
  the last, cancelled program hiding edit and publish.

## Polish

- **T140** Solution launch profile starting API on 7001 and Web on 7002; two-terminal fallback
  documented.
- **T141** [P] Update the root `README.md`: Phase 2 section, the layer diagram including
  `Contracts` and `Client`, the note that sharing `Contracts` suits a single repo and not
  independently deployed services, and the Playwright opt-in command.
- **T142** [P] XML doc comments on every public type in `Client` and `Web`, stating layer and role.
- **T143** Run `dotnet build` with warnings-as-errors and both test suites. Then run the Playwright
  suite. All green.

## Definition of done

- [ ] T101–T143 complete
- [ ] Constitution at v1.1.0 with the addendum committed
- [ ] Phase 1 tests still pass unmodified after the Contracts extraction
- [ ] Architecture tests T106–T109 pass
- [ ] All twelve acceptance scenarios pass as Playwright tests
- [ ] Both applications start from the solution launch profile
- [ ] Zero `[Authorize]` attributes, zero `Microsoft.Identity.*` packages, zero tenant or client
      IDs anywhere in the solution
