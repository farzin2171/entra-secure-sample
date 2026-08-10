# Research: Event Programs Web Client

**Feature**: `002-events-web-client` | **Date**: 2026-08-10
**Input**: [spec.md](spec.md), [plan.md](plan.md), `docs/phase2-plan.md`, Phase 1 artifacts

No NEEDS CLARIFICATION markers remained after `/speckit-clarify` (three questions resolved:
no-JS operation required, fixed page size, accessibility descoped). The research below records
the technology and pattern decisions and the alternatives they beat.

## R1 — Sharing the wire format: extract `EntraSample.Events.Contracts`

- **Decision**: Extract the DTOs from `EntraSample.Events.Api/Contracts` into a new
  dependency-free assembly `EntraSample.Events.Contracts`, referenced by both `Api` and the new
  `Client`. Ratified as the Article I addendum, constitution v1.1.0.
- **Rationale**: One definition of the wire format on both sides of the HTTP boundary; neither
  side references the other, so the boundary stays real for Phase 3's token demonstration.
- **Alternatives considered**:
  - *Duplicate the DTOs in the client* — two definitions drift; a teaching sample that
    demonstrates drift teaches the wrong thing.
  - *Client references `EntraSample.Events.Api`* — the web app would take a dependency on the
    whole API host including its Services and Data graph; violates the spirit of Article I
    outright and turns the HTTP boundary into a decoration.
- **Note**: The extraction moves five files (`CreateEventProgramRequest`,
  `UpdateEventProgramRequest`, `ListEventProgramsRequest`, `EventProgramResponse`,
  `PagedResponse`) plus a status enum for the wire (`EventProgramStatusDto`). Phase 1
  integration tests must stay green after the move, before feature work starts.

## R2 — Application shape: ASP.NET Core 10 MVC with Razor views

- **Decision**: Server-rendered MVC (controllers + Razor views), not a SPA and not Razor Pages.
- **Rationale**: Mirrors the Equisoft.Apply server-rendered stack; Phase 3's OIDC
  sign-in/token-holding flow is far clearer server-side than in a SPA; MVC controllers give the
  `ApiResult`-switching pattern a single obvious home. Server rendering also makes FR-121
  (works without JavaScript) natural rather than a retrofit.
- **Alternatives considered**: SPA (React/Blazor WASM) — moves the token story into the browser,
  exactly what the sample wants to avoid teaching first; Razor Pages — viable, but the
  controller-per-resource shape matches the Phase 1 API and the team's MVC conventions.

## R3 — Styling: Bootstrap 5 as static assets, no build step

- **Decision**: Bootstrap 5 served from `wwwroot` (or CDN with local fallback); no npm, no
  bundler, no SASS pipeline.
- **Rationale**: The sample teaches auth, not tooling (Article IX). A gulp/SASS pipeline would
  be noise. Bootstrap's form, badge, alert, and pagination components cover every UI element the
  spec names (status badges, alerts, pager) with plain markup.
- **Alternatives considered**: Tailwind (requires a build step), hand-rolled CSS (more code to
  read, teaches nothing relevant).

## R4 — API access: typed `HttpClient` via `IHttpClientFactory`

- **Decision**: One typed client `EventProgramApiClient : IEventProgramApiClient` registered
  through `AddEventProgramApiClient(config)`, base address bound from `EventsApi:BaseUrl`
  (FR-118).
- **Rationale**: `IHttpClientFactory` gives correct handler lifetime management and — decisive
  here — a `DelegatingHandler` slot where Phase 3's `ApiTokenHandler` already sits as a no-op.
  Phase 3 changes the handler's body, not the registration or the controllers.
- **Alternatives considered**: Raw `HttpClient` singletons (lifetime pitfalls, no handler
  pipeline), Refit/Flurl (extra dependency and magic; hand-written client is ~7 methods and
  is itself teaching material).

## R5 — Resilience: `Microsoft.Extensions.Http.Resilience` standard handler

- **Decision**: `AddStandardResilienceHandler()` on the typed client — retry with backoff,
  circuit breaker, and total-request timeout — with the timeout tuned short (~5s total) so the
  service-unavailable page appears promptly when the API is down.
- **Rationale**: The spec's edge cases (API unreachable / times out → friendly page, FR-115)
  need a bounded wait; the standard handler provides it without hand-rolled Polly wiring.
  Resolves the timeout question deferred from clarification: the total-timeout setting is the
  single knob, set in `AddEventProgramApiClient`.
- **Alternatives considered**: Manual Polly policies (more wiring to explain, same outcome),
  no resilience (first transient blip becomes a user-facing error page).

## R6 — Error surface: `ProblemDetails` parsed in `Client`, translated to `ApiResult`

- **Decision**: The client reads RFC 7807 bodies (`ProblemDetails` /
  `ValidationProblemDetails`) and maps status codes to a closed set of outcomes:
  200/201/204 → success; 400 → validation (errors dictionary); 404 → notFound; 409 → conflict
  (detail message); 403 → forbidden; network failure/timeout/5xx → unavailable. Raw payloads and
  exceptions never cross into controllers or views (FR-116).
- **Rationale**: The API's failure modes are expected traffic (FR-112, FR-113). A discriminated
  result makes every controller action a total switch — the compiler and tests can see that all
  outcomes are handled, which is exactly what scenarios 7 and 12 assert.
- **Alternatives considered**: Throwing typed exceptions from the client (turns routine 409s
  into control-flow-by-exception and invites a global exception-page shortcut that violates
  FR-113's "readable message on the details page").

## R7 — Duplicate submission protection

- **Decision**: POST-redirect-GET on every success path plus per-request anti-forgery tokens
  (FR-117); a re-POST of a stale form fails token validation and is rejected as an invalid
  request. No idempotency keys.
- **Rationale**: Satisfies the spec's edge case ("a form is submitted twice → rejected as an
  invalid request") with mechanisms the framework already provides; the spec's assumptions
  explicitly scope idempotency to per-form-token.
- **Alternatives considered**: Idempotency keys on the API (Phase 1 API is frozen; out of
  scope), JavaScript double-click guards (insufficient alone under FR-121, though harmless as
  enhancement).

## R8 — State gating in views: status now, permissions later

- **Decision**: Action visibility is computed from program status (FR-109) AND
  `IUserPermissions` (always-true in Phase 2), as two separate boolean clauses in the views.
- **Rationale**: Status gating is real now; permission gating is Phase 3's job and is inert now.
  Keeping them as separate clauses from the start prevents Phase 3 from having to disentangle
  them. Legal actions per status: Draft → edit, publish, delete; Published → edit, cancel,
  delete; Cancelled → delete only.
- **Alternatives considered**: Deriving action availability from API responses (HATEOAS-style
  links) — the Phase 1 contract has no link relations and adding them reshapes the API for a
  presentation concern.

## R9 — DI: Autofac `WebModule`

- **Decision**: Autofac with a `WebModule`, consistent with Phase 1's `RepositoryModule` /
  `ServiceModule` (Article V). The typed client stays in `IServiceCollection` via
  `AddEventProgramApiClient` (that is where `IHttpClientFactory` lives); `WebModule` registers
  web-layer services (`IUserPermissions` → `AllowAllUserPermissions`).
- **Alternatives considered**: Pure `Microsoft.Extensions.DependencyInjection` — would work, but
  breaks the module-registration convention the constitution mandates and Phase 1 established.

## R10 — Testing strategy

- **Decision**: Three layers.
  1. **Unit tests** (`Web.UnitTests`): `ApiResult` mapping from stubbed HTTP responses,
     `CatalogueQuery` ↔ query-string round-tripping, `ValidationProblemDetails` → `ModelState`
     copying, view-model construction.
  2. **Integration tests** (in `Web.UnitTests` via `WebApplicationFactory`): controller actions
     against a stubbed API message handler — every `ApiResult` arm per action, anti-forgery
     enforcement, PRG redirects, error pages.
  3. **UI tests** (`Web.UiTests`, Playwright, opt-in): the twelve acceptance scenarios
     end-to-end against both running projects, JavaScript disabled for the core-flow runs
     (FR-121).
  Architecture tests extend the existing `EntraSample.Events.ArchitectureTests` project.
- **Rationale**: Browser-level assertions are what FR-101–FR-121 actually claim; but Playwright
  downloads a browser, so it must not sit in the default `dotnet test` path (Article IX).
- **Alternatives considered**: Selenium (heavier, flakier), bUnit (component-level only — cannot
  assert full-page flows), putting Playwright in the default test run (breaks zero-dependency
  first run).

## R11 — Catalogue paging default

- **Decision**: Fixed page size = the API's default (20, max 100 honoured if a shared URL
  carries one). No UI control (clarification 2026-08-10).
- **Rationale**: No scenario has the coordinator changing page size; honouring a URL value keeps
  FR-105's shareable-view promise intact.

## R12 — Accessibility

- **Decision**: No accessibility commitments this phase beyond usable tablet/phone widths
  (FR-119), per clarification 2026-08-10. Bootstrap's default markup patterns are used as-is.
- **Rationale**: Explicit user decision; revisit in a later phase.
