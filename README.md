# entra-secure-sample

A three-phase teaching sample: an event-programs API (Phase 1), a server-rendered MVC web
client consuming it over real HTTP (Phase 2), and Microsoft Entra ID protecting both — app-only
authentication on the API (Phase 3a) and delegated, browser-based sign-in on the web client
(Phase 3b), both in this code now. The API is the system of record for an organization's event
programs — create, browse, update, delete, and transition them (draft → published → cancelled)
over seven HTTP endpoints with strict validation and RFC 7807 error reporting. The web client is
the coordinator's window onto it: catalogue with paging/filter/search, full lifecycle with
confirmations, and the API's rules rendered as readable, field-anchored feedback — now signing
in with a real Microsoft Entra ID account to call the now-protected API on the coordinator's
behalf.

See [docs/README-roadmap.md](docs/README-roadmap.md) for the full phase roadmap,
[specs/001-events-api/](specs/001-events-api/) for the API's specification,
[specs/002-events-web-client/](specs/002-events-web-client/) for the web client's,
[specs/003-api-entra-id/](specs/003-api-entra-id/) for the API's Entra ID security, and
[specs/004-web-entra-auth/](specs/004-web-entra-auth/) for the web client's Entra ID sign-in.

## Run

Requires the .NET 10 SDK — nothing else. No database, no container, no tenant, no Node.js.

Two processes, two terminals (or the solution's multi-project launch profile,
`EntraSample.slnLaunch`, which starts both):

```powershell
dotnet run --project src/EntraSample.Events.Api --launch-profile https   # https://localhost:7001
dotnet run --project src/EntraSample.Events.Web --launch-profile https   # https://localhost:7002
```

Open **https://localhost:7002** — the catalogue shows the API's six seeded programs. The web
app finds the API through configuration only
(`src/EntraSample.Events.Web/appsettings.Development.json` → `EventsApi:BaseUrl`), never a
compiled-in address.

The API alone also serves:

- `/scalar` — interactive API documentation; exercise every endpoint from the browser
- `/openapi/v1.json` — the machine-readable OpenAPI document
- `/api/event-programs` — the seeded catalogue itself

> **Note**: the API's data is in-memory. Restarting the API resets it to the six seeded
> programs — mid-demo restarts lose your changes. Expected; inherited from Phase 1.

> **Note (Phase 3a/3b)**: the API now requires a valid Entra ID token on every request, and the
> web client now acquires one — a delegated token for a signed-in user, or an app-only token for
> an anonymous visitor reading the catalogue. Running either process against a real tenant needs
> the one-time Entra ID setup in
> [specs/004-web-entra-auth/quickstart.md](specs/004-web-entra-auth/quickstart.md) §1; without it,
> both processes still start, but every page that calls the API shows the service-unavailable
> page (the same graceful degradation the API being down produces) rather than real data. See
> [Phase 3b — signing in on the web client](#phase-3b--signing-in-on-the-web-client) below.

## Test

```powershell
dotnet test
```

| Project | Verifies |
|---|---|
| `EntraSample.Events.UnitTests` | Domain invariants and service logic |
| `EntraSample.Events.IntegrationTests` | Every API acceptance scenario through the real pipeline |
| `EntraSample.Events.Web.UnitTests` | The typed client's `ApiResult` mapping against stubbed HTTP; controller outcomes, anti-forgery, PRG, and error pages via `WebApplicationFactory` with a scripted API handler; Phase 3b's sign-in/sign-out branching, initials/permissions mapping, and re-challenge paths via a test authentication scheme and a stubbed token acquisition — no real tenant contacted |
| `EntraSample.Events.ArchitectureTests` | The layering rules below — violations fail the build |

### UI tests (opt-in — downloads a browser)

The Playwright suite drives the full browser-level acceptance scenarios — catalogue browsing plus
create/edit/publish/cancel/delete — against both real processes, running the core flows with
JavaScript disabled. It is deliberately **not** part of `EntraSample.sln`, so the default
`dotnet test` stays dependency-free (constitution Article IX):

```powershell
dotnet build tests/EntraSample.Events.Web.UiTests
pwsh tests/EntraSample.Events.Web.UiTests/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test tests/EntraSample.Events.Web.UiTests
```

The suite starts its own API and web processes on test-only ports (5101/5102) — no need to run
anything first, and no clash with a dev session on 7001/7002. Both processes run under
`ASPNETCORE_ENVIRONMENT=UiTest`, a name reached only by this suite, which activates a matching
pair of test-only authentication bypass schemes (`UiTestAuthenticationHandler` in the Web app,
`UiTestBearerAuthenticationHandler` in the API — see [specs/004-web-entra-auth/quickstart.md
§4](specs/004-web-entra-auth/quickstart.md)) so the suite's write scenarios keep exercising real
HTTP end to end without a live Entra ID tenant to complete an interactive sign-in against.

## Phase 3a — securing the API

Every one of the API's seven endpoints now requires a valid Microsoft Entra ID token (app-only,
client-credentials flow), gated by four independently-grantable permissions —
`EventPrograms.Read`/`.Write`/`.Publish`/`.Cancel` — enforced per action. `dotnet test` itself
stays zero-dependency (constitution Article IX): the integration suite authenticates through an
in-process `Test` scheme, never a real tenant.

The *live* demo is a different story — it needs a real Entra ID tenant and Postman:

```powershell
dotnet run --project src/EntraSample.Events.Api --launch-profile https   # https://localhost:7001
```

Full walkthrough — registering the API and two Postman clients in Entra ID, acquiring a token,
and the side-by-side 200-vs-403 demonstration that proves per-permission enforcement is real —
is in [specs/003-api-entra-id/quickstart.md](specs/003-api-entra-id/quickstart.md).

## Phase 3b — signing in on the web client

The web client now signs users in with Microsoft Entra ID (OpenID Connect) and exchanges that
session for a delegated access token on every call it makes to the API — real browser sign-in,
not Postman. The programme list and program details stay reachable anonymously (read-only, no
write controls); every action that creates, edits, publishes, cancels, or deletes a program
requires signing in first. An anonymous visitor still sees real catalogue data: the web app
acquires an app-only token for its own service principal in that case, rather than leaving the
page unreachable.

```powershell
dotnet run --project src/EntraSample.Events.Api --launch-profile https   # https://localhost:7001
dotnet run --project src/EntraSample.Events.Web --launch-profile https   # https://localhost:7002
```

Full walkthrough — the one-time Entra ID app registration and role assignments, the two demo
accounts (full-access and read-only), and the sign-in/sign-out/permission-boundary tour — is in
[specs/004-web-entra-auth/quickstart.md](specs/004-web-entra-auth/quickstart.md).

## Architecture

Seven source projects, dependencies flowing strictly downward (enforced by NetArchTest rules):

```text
          THE WEB SLICE (Phase 2, Entra ID sign-in Phase 3b)   THE API SLICE (Phase 1, Entra ID Phase 3a)
┌─────────────────────────────────────────────┐ ┌─────────────────────────────────────────────┐
│ EntraSample.Events.Web                      │ │ EntraSample.Events.Api                      │
│   (MVC + Razor: catalogue, lifecycle pages, │ │   (HTTP edge: controllers, validators,      │
│    OpenID Connect sign-in, claims-backed    │ │    ProblemDetails middleware, OpenAPI)      │
│    IUserPermissions, anti-forgery)          │ │                                              │
└──────────────┬──────────────────────────────┘ └───────┬─────────────────────┬───────────────┘
               ▼                                        │                     ▼
┌─────────────────────────────────────────────┐         │       ┌─────────────────────────────┐
│ EntraSample.Events.Client                   │         │       │ EntraSample.Events.Services │
│   (typed HttpClient → ApiResult outcomes,   │  real   │       │   (business logic, auth     │
│    ApiTokenHandler acquires a delegated or  │  HTTP   │       │    seam)                    │
│    app-only token, resilience)              │         │       │                             │
└──────────────┬──────────────────────────────┘ ──────► │       └──────────────┬──────────────┘
               ▼                                        ▼                      ▼
┌─────────────────────────────────────────────────────────────┐ ┌─────────────────────────────┐
│ EntraSample.Events.Contracts                                │ │ EntraSample.Events.Data     │
│   (the wire format: request/response DTOs, status enum —    │ │   (DbContext contained here,│
│    zero references, no behaviour; shared by Api and Client) │ │    repositories, seeding)   │
└─────────────────────────────────────────────────────────────┘ └──────────────┬──────────────┘
                                                                                ▼
                                                                 ┌─────────────────────────────┐
                                                                 │ EntraSample.Events.Domain   │
                                                                 │   (EventProgram entity owns │
                                                                 │    its invariants)          │
                                                                 └─────────────────────────────┘
```

The architecture tests pin the rules: `Web` references **no** server assembly (`Api`,
`Services`, `Data`, `Domain`); `Contracts` references nothing and carries no behaviour;
`Contracts` is referenced only by `Api` and `Client`; no EF Core type appears anywhere in the
web slice. The web app holds no data of its own — everything it shows crossed the HTTP
boundary, which is what makes Phase 3's token flow a real demonstration.

> **Warning — don't generalize the shared `Contracts` assembly.** Sharing one DTO assembly
> between client and server is right for a single-repo sample and keeps the wire format from
> drifting. Between independently deployed services it couples their release cycles — there
> you'd version the contract (OpenAPI-generated clients, package versioning) instead.

## Seed data

The API starts with six realistic programs so the catalogue is demonstrable immediately: two
published future events, two future drafts (handy for demoing publish and update), one
cancelled meetup (visible but read-only, handy for demoing 409s), and one past published summit
(exercises ordering and search). Data lives in memory only — restarting resets to the seed.

## Deliberate choices — do not copy into production

- **EF Core InMemory persistence**: zero external dependencies, but not relational — no
  constraints, no transactions — and data resets on every restart.
- **All three named Phase 1/2 seams are now activated**: `IEventProgramAuthorizationContext`
  (API, Phase 3a) by the claims-backed `EntraAuthorizationContext`; `ApiTokenHandler` (client,
  Phase 3b) now acquires a delegated token for a signed-in user or an app-only token otherwise;
  `IUserPermissions` (web, Phase 3b) by the claims-backed `ClaimsUserPermissions`, reading the API
  access token's `roles` claim. See [Phase 3a](#phase-3a--securing-the-api) and
  [Phase 3b](#phase-3b--signing-in-on-the-web-client) above.
- **In-memory token cache** (`AddInMemoryTokenCaches`, Phase 3b): fine for a single-instance dev
  demo; a real deployment needs `AddDistributedTokenCaches` so tokens survive a restart or scale
  out across instances (FR-010).
- **The `UiTest` environment name** (Phase 3b): a test-only authentication bypass, gated by
  `ASPNETCORE_ENVIRONMENT=UiTest`, exists in both `Program.cs` files so
  `EntraSample.Events.Web.UiTests` can drive real create/edit/publish/cancel/delete flows without
  a live tenant to sign in against (research.md R5 addendum in
  [specs/004-web-entra-auth/](specs/004-web-entra-auth/)). Never set this environment name outside
  that test suite.
- **Shared `Contracts` assembly**: see the warning above.
