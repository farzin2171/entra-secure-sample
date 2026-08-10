# Implementation Plan: Event Programs Web Client

**Branch**: `002-events-web-client` | **Date**: 2026-08-10 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/002-events-web-client/spec.md`
**Constitution**: v1.1.0 (Article I addendum — Shared Contracts — ratified as a prerequisite of this plan)

## Summary

Build the coordinator-facing web client for the Event Programs API: a server-rendered ASP.NET
Core MVC application that presents the catalogue (list, page, filter, search — all reflected in
the address bar), the full program lifecycle (create, edit, publish, cancel, delete with
confirmations), and the API's rules as readable, field-anchored feedback rather than raw error
payloads. It holds no data of its own. Technically: MVC with Razor views over a typed
`HttpClient` (`EntraSample.Events.Client`) that returns discriminated `ApiResult` outcomes; the
wire-format DTOs are extracted from the API into a new shared `EntraSample.Events.Contracts`
assembly so neither side references the other. Every flow works with JavaScript disabled
(FR-121); browser-side validation is progressive enhancement. Two Phase 3 seams are placed now
and inert: `ApiTokenHandler` (token acquisition) and `IUserPermissions` (per-user gating).

## Technical Context

**Language/Version**: C# / .NET 10 (ASP.NET Core MVC, Razor views)
**Primary Dependencies**: ASP.NET Core MVC; `IHttpClientFactory` typed client; `Microsoft.Extensions.Http.Resilience` (standard resilience handler); Autofac (`WebModule`); Bootstrap 5 via static assets (no build step); `System.Text.Json` web defaults
**Storage**: None — the web application persists nothing (spec: out of scope); all data comes from the Event Programs API over HTTP
**Testing**: xUnit + FluentAssertions; `WebApplicationFactory` with a stubbed API message handler for controller/integration tests; NetArchTest for the new dependency rules; Playwright (separate, opt-in project) for the twelve browser-level acceptance scenarios
**Target Platform**: Cross-platform ASP.NET Core web app (`dotnet run`); API on `https://localhost:7001`, web app on `https://localhost:7002`
**Project Type**: Web application (server-rendered front end consuming the Phase 1 web service)
**Performance Goals**: Catalogue and detail pages render in under 1 second against the local API (SC-001/SC-002 are user-journey timings; no additional targets — see research.md)
**Constraints**: No authentication or tokens (Phase 3); no EF Core or server-assembly reference in the web solution slice; every flow functional with JavaScript disabled (FR-121); API base address from configuration only (FR-118); anti-forgery on every state-changing POST (FR-117); no exception detail shown to the coordinator (FR-116)
**Scale/Scope**: Teaching sample — 1 controller, ~10 views, 3 new source projects (`Contracts`, `Client`, `Web`), 2 new test projects; fixed page size = API default (20)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Article | Gate | Compliance |
|---|---|---|
| I (as amended, v1.1.0) — Layered architecture + Shared Contracts | Dependencies flow downward; `Contracts` is wire-format only; `Web` references no server assembly | PASS — five source projects; `Web → Client → Contracts`; `Api → Contracts` replaces `Api/Contracts` folder; `Web` has no reference to `Api`, `Services`, `Data`, or `Domain` |
| II — DbContext containment | `ApplicationDbContext` only in `.Data` | PASS — the web slice (`Contracts`, `Client`, `Web`) has no EF Core reference at all |
| III — Repository pattern | Entities persist via repositories | N/A for Web (no data layer); `IEventProgramApiClient` is the analogous seam — one interface, one implementation, no HTTP types leaking past it |
| IV — Service layer ownership | Controllers inject interfaces only | PASS — `EventProgramsController` injects `IEventProgramApiClient` only; no `HttpClient` or handler types in controllers |
| V — Registration discipline | Module-based registration | PASS — `WebModule.cs` (Autofac) for web services; `AddEventProgramApiClient(config)` extension owns the typed-client pipeline |
| VI — Verifiable architecture | Architecture tests gate the build | PASS — new NetArchTest rules: `Web` references no server assembly; `Contracts` references nothing; no EF Core in the web slice (T106–T108) |
| VII — Contract-first API | DTOs at the boundary; RFC 7807 | PASS — consumes the shared `Contracts` DTOs; view models are separate types; `ProblemDetails`/`ValidationProblemDetails` parsed in `Client`, translated to typed results (FR-112/113/116) |
| VIII — Security seam | Named seams, permissive defaults, no secrets | PASS — `ApiTokenHandler` (no-op `DelegatingHandler`) and `IUserPermissions`/`AllowAllUserPermissions`; zero Entra ID packages, zero `[Authorize]` attributes; API address is non-secret config |
| IX — Demonstrability | `dotnet run`, zero external deps, clarity | PASS — Bootstrap via static assets (no node/npm); two `dotnet run`s (documented) or multi-project launch profile; XML doc comments on every public type; Playwright kept opt-in so default setup stays dependency-free |
| X — Conventions | Branch/commit conventions, artifacts first | PASS — feature branch `002-events-web-client` (Spec Kit sequential numbering, matching `001-events-api` precedent); spec/plan/tasks committed before implementation |

**Initial check: PASS.** The one structural change this feature needs — a fifth assembly for
shared DTOs — was ratified as the Article I addendum (constitution v1.1.0) before this plan was
drawn, per the governance process. Post-design re-check: PASS (see below the design sections).

## Project Structure

### Documentation (this feature)

```text
specs/002-events-web-client/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   ├── event-program-api-client.md   # IEventProgramApiClient + ApiResult contract
│   └── web-routes.md                 # Page/route contract (URLs, verbs, outcomes)
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
src/
├── EntraSample.Events.Contracts/            NEW — extracted from Api/Contracts
│   ├── CreateEventProgramRequest.cs
│   ├── UpdateEventProgramRequest.cs
│   ├── ListEventProgramsRequest.cs
│   ├── EventProgramResponse.cs
│   ├── PagedResponse.cs
│   └── EventProgramStatusDto.cs
├── EntraSample.Events.Client/               NEW — typed HTTP client
│   ├── IEventProgramApiClient.cs
│   ├── EventProgramApiClient.cs
│   ├── ApiResult.cs                         success | validation | notFound | conflict | forbidden | unavailable
│   ├── Authentication/ApiTokenHandler.cs    no-op DelegatingHandler; Phase 3 seam
│   └── ServiceCollectionExtensions.cs       AddEventProgramApiClient(config)
├── EntraSample.Events.Web/                  NEW — MVC front end
│   ├── Program.cs
│   ├── Controllers/EventProgramsController.cs
│   ├── Models/
│   │   ├── EventProgramListViewModel.cs
│   │   ├── EventProgramDetailsViewModel.cs
│   │   ├── EventProgramFormViewModel.cs
│   │   └── CatalogueQuery.cs
│   ├── Security/
│   │   ├── IUserPermissions.cs              CanEdit / CanPublish / CanDelete / DisplayName
│   │   └── AllowAllUserPermissions.cs       Phase 3 replaces this
│   ├── Views/
│   │   ├── Shared/{_Layout,_UserNav,_StatusBadge,_Pager,_Alerts}.cshtml
│   │   ├── Shared/{NotFound,ServiceUnavailable,Error}.cshtml
│   │   └── EventPrograms/{Index,Details,Create,Edit,Delete,Cancel}.cshtml
│   └── Modules/WebModule.cs
└── EntraSample.Events.Api/                  CHANGED — Contracts/ folder removed,
                                             project references EntraSample.Events.Contracts

tests/
├── EntraSample.Events.Web.UnitTests/        # Client result mapping, CatalogueQuery, view models
├── EntraSample.Events.Web.UiTests/          # Playwright — opt-in, excluded from default run
└── EntraSample.Events.ArchitectureTests/    CHANGED — new rules for the web slice
```

**Structure Decision**: The existing single-solution layout gains three source projects and two
test projects. `Contracts` is extracted (moved, not copied) from `EntraSample.Events.Api/Contracts`
so the API and the client share one definition of the wire format — the Article I addendum
governs who may reference it. `Web` reaches data exclusively through `Client` over HTTP, which is
what makes Phase 3's token flow a real demonstration rather than a decoration over an in-process
call. `Cancel.cshtml` and `Delete.cshtml` exist as dedicated confirmation pages because of the
no-JavaScript clarification (FR-121).

## Design Highlights

### The client contract

```csharp
public interface IEventProgramApiClient
{
    Task<ApiResult<PagedResponse<EventProgramResponse>>> SearchAsync(CatalogueQuery query, CancellationToken ct);
    Task<ApiResult<EventProgramResponse>> GetByIdAsync(Guid id, CancellationToken ct);
    Task<ApiResult<EventProgramResponse>> CreateAsync(CreateEventProgramRequest request, CancellationToken ct);
    Task<ApiResult> UpdateAsync(Guid id, UpdateEventProgramRequest request, CancellationToken ct);
    Task<ApiResult> PublishAsync(Guid id, CancellationToken ct);
    Task<ApiResult> CancelAsync(Guid id, CancellationToken ct);
    Task<ApiResult> DeleteAsync(Guid id, CancellationToken ct);
}
```

`ApiResult` is a discriminated outcome, not an exception channel. The API's failure modes are
expected traffic, not exceptional: a 409 means the coordinator clicked publish on something that
just got cancelled, and that is a message on a page, not a 500. Controllers switch on the outcome:

```csharp
return result switch
{
    { IsSuccess: true }           => RedirectToAction(nameof(Index)).WithSuccess("Program published."),
    { IsValidationFailure: true } => RedisplayForm(vm, result.Errors),
    { IsNotFound: true }          => View("NotFound"),
    { IsConflict: true }          => RedirectToDetails(id).WithWarning(result.Message),
    { IsForbidden: true }         => View("AccessDenied"),      // unreachable until Phase 3
    _                             => View("ServiceUnavailable")
};
```

The `IsForbidden` arm is written now and unreachable now. That is deliberate, for the same reason
`IEventProgramAuthorizationContext` exists in Phase 1.

### Validation strategy

Client-side validation uses data annotations on `EventProgramFormViewModel` plus jQuery
unobtrusive validation — enough for FR-111's first clause, and strictly progressive enhancement
per FR-121. The API remains the authority. On a 400, the `ValidationProblemDetails` `errors`
dictionary is copied into `ModelState` by property name, so FR-112 falls out of the standard
Razor tag helpers with no bespoke rendering.

This means DTO property names and view-model property names must match. Where they cannot, the
client maps explicitly and the mapping is unit-tested — a silent mismatch here shows up as a
validation message that renders nowhere, which is a miserable bug to chase.

### The two Phase 3 seams

**`ApiTokenHandler`** — a `DelegatingHandler` registered on the typed client. In Phase 2 it calls
`base.SendAsync` and nothing else. In Phase 3 it acquires a token via the on-behalf-of flow and
sets the `Authorization` header. The registration in `ServiceCollectionExtensions` does not change.

**`IUserPermissions`** — injected into views via `@inject`. `AllowAllUserPermissions` returns
`true` for everything and `"Guest"` as the display name. Views already read it:

```cshtml
@if (Permissions.CanPublish && Model.Status == Draft)
{
    <form asp-action="Publish" asp-route-id="@Model.Id" method="post">...</form>
}
```

Note the two conditions. Status gating is Phase 2's job and is real now (FR-109). Permission
gating is Phase 3's job and is inert now. Keeping them as separate clauses from the start
prevents the Phase 3 change from having to disentangle them.

`_UserNav.cshtml` renders a "Not signed in" placeholder against the same interface (FR-120), and
becomes the sign-in/sign-out control in Phase 3.

### No-JavaScript operation (FR-121)

Every state change is a plain HTML `<form method="post">` with an anti-forgery token. Cancel and
delete confirmations are dedicated GET pages (`Cancel.cshtml`, `Delete.cshtml`) whose POST
performs the action — no `confirm()` dialogs on the critical path. Validation errors render
server-side via `ModelState`; jQuery unobtrusive validation layers on top when scripting is
available. Duplicate submissions are rejected by the anti-forgery token becoming stale after use
combined with the POST-redirect-GET pattern (see research.md R7).

### Running both projects

A solution-level multi-project launch profile starts the API on `https://localhost:7001` and the
web app on `https://localhost:7002`, with `EventsApi:BaseUrl` in the web app's
`appsettings.Development.json` pointing at the former. The two-terminal fallback is documented in
the README and quickstart for anyone whose tooling ignores the profile.

## Post-Design Constitution Re-Check

PASS — the Phase 1 design artifacts (data-model.md, contracts/, quickstart.md) introduce nothing
outside the gates above. The only structural addition remains the `Contracts` assembly already
ratified in v1.1.0. `Web`'s dependency list in the design is exactly `Client` (+ framework);
`Client`'s is exactly `Contracts` (+ framework); `Contracts`' is empty.

## Risks

- **The API restarts and loses its seed data mid-demo.** Inherited from Phase 1's InMemory
  choice. Note it in the README next to the existing warning.
- **Playwright adds a browser download to first-run setup**, which cuts against Article IX's
  zero-dependency promise. Keep the UI tests in a separate project excluded from the default
  `dotnet test` run, and document the opt-in command.
- **Sharing `Contracts` couples client and server versioning.** Correct for a single-repo
  sample, wrong for independently deployed services. Say so in the README so nobody generalises
  it.
- **Extracting `Contracts` touches Phase 1 code.** The move is mechanical (namespace change +
  project reference) but Phase 1's integration tests must stay green before any Phase 2 feature
  work begins — the extraction is the first task group and gates the rest.

## Phase Gate

Phase 2 is done when both projects run together, all twelve acceptance scenarios pass as
Playwright tests, the architecture tests confirm `Web` references no server assembly, and the
solution still contains zero Entra ID packages and zero `[Authorize]` attributes.

## Complexity Tracking

*No unjustified constitution violations. The fifth-assembly addition was handled by constitutional
amendment (v1.1.0) rather than exception — the alternatives (DTO duplication, or the web app
referencing the API host) are recorded in research.md R1 and were rejected because a teaching
sample that demonstrates drift or a fake HTTP boundary teaches the wrong thing.*
