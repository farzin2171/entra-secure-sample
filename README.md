# entra-secure-sample

A three-phase teaching sample: an event-programs API (Phase 1), a server-rendered MVC web
client consuming it over real HTTP (Phase 2), and Microsoft Entra ID protecting both — app-only
authentication on the API now (Phase 3a, this code), delegated/browser sign-in on the web client
still pending (Phase 3b). The API is the system of record for an organization's event programs —
create, browse, update, delete, and transition them (draft → published → cancelled) over seven
HTTP endpoints with strict validation and RFC 7807 error reporting. The web client is the
coordinator's window onto it: catalogue with paging/filter/search, full lifecycle with
confirmations, and the API's rules rendered as readable, field-anchored feedback — still calling
the now-protected API unauthenticated until Phase 3b lands.

See [docs/README-roadmap.md](docs/README-roadmap.md) for the full phase roadmap,
[specs/001-events-api/](specs/001-events-api/) for the API's specification,
[specs/002-events-web-client/](specs/002-events-web-client/) for the web client's, and
[specs/003-api-entra-id/](specs/003-api-entra-id/) for the API's Entra ID security.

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

> **Note (Phase 3a)**: the API now requires a valid Entra ID token on every request. The web
> client (Phase 2) does not send one yet — that's Phase 3b. Browsing **https://localhost:7002**
> will show error pages on every page that calls the API until then. To exercise the secured API
> today, use Postman against the API alone — see
> [Phase 3a — securing the API](#phase-3a--securing-the-api) below and
> [specs/003-api-entra-id/quickstart.md](specs/003-api-entra-id/quickstart.md).

## Test

```powershell
dotnet test
```

| Project | Verifies |
|---|---|
| `EntraSample.Events.UnitTests` | Domain invariants and service logic |
| `EntraSample.Events.IntegrationTests` | Every API acceptance scenario through the real pipeline |
| `EntraSample.Events.Web.UnitTests` | The typed client's `ApiResult` mapping against stubbed HTTP; controller outcomes, anti-forgery, PRG, and error pages via `WebApplicationFactory` with a scripted API handler |
| `EntraSample.Events.ArchitectureTests` | The layering rules below — violations fail the build |

### UI tests (opt-in — downloads a browser)

The Playwright suite drives the twelve browser-level acceptance scenarios against both real
processes, running the core flows with JavaScript disabled. It is deliberately **not** part of
`EntraSample.sln`, so the default `dotnet test` stays dependency-free (constitution Article IX):

```powershell
dotnet build tests/EntraSample.Events.Web.UiTests
pwsh tests/EntraSample.Events.Web.UiTests/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test tests/EntraSample.Events.Web.UiTests
```

The suite starts its own API and web processes on test-only ports (5101/5102) — no need to run
anything first, and no clash with a dev session on 7001/7002.

## Phase 3a — securing the API

Every one of the API's seven endpoints now requires a valid Microsoft Entra ID token (app-only,
client-credentials flow), gated by four independently-grantable permissions —
`EventPrograms.Read`/`.Write`/`.Publish`/`.Cancel` — enforced per action. `dotnet test` itself
stays zero-dependency (constitution Article IX): the integration suite authenticates through an
in-process `Test` scheme, never a real tenant.

The *live* demo is a different story — it needs a real Entra ID tenant and Postman (there is no
browser sign-in yet; that's Phase 3b):

```powershell
dotnet run --project src/EntraSample.Events.Api --launch-profile https   # https://localhost:7001
```

Full walkthrough — registering the API and two Postman clients in Entra ID, acquiring a token,
and the side-by-side 200-vs-403 demonstration that proves per-permission enforcement is real —
is in [specs/003-api-entra-id/quickstart.md](specs/003-api-entra-id/quickstart.md).

## Architecture

Seven source projects, dependencies flowing strictly downward (enforced by NetArchTest rules):

```text
              THE WEB SLICE (Phase 2)                    THE API SLICE (Phase 1)
┌─────────────────────────────────────────────┐ ┌─────────────────────────────────────────────┐
│ EntraSample.Events.Web                      │ │ EntraSample.Events.Api                      │
│   (MVC + Razor: catalogue, lifecycle pages, │ │   (HTTP edge: controllers, validators,      │
│    IUserPermissions seam, anti-forgery)     │ │    ProblemDetails middleware, OpenAPI)      │
└──────────────┬──────────────────────────────┘ └───────┬─────────────────────┬───────────────┘
               ▼                                        │                     ▼
┌─────────────────────────────────────────────┐         │       ┌─────────────────────────────┐
│ EntraSample.Events.Client                   │         │       │ EntraSample.Events.Services │
│   (typed HttpClient → ApiResult outcomes,   │  real   │       │   (business logic, auth     │
│    ApiTokenHandler seam, resilience)        │  HTTP   │       │    seam)                    │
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
- **The web client still has no authentication**: Phase 3a secures the API only — `Web` calls
  it with no token and will see 401s until Phase 3b adds the sign-in flow. Two of the three
  named seams are still inert: `ApiTokenHandler` (client, a no-op `DelegatingHandler` where token
  acquisition will live) and `IUserPermissions` (web, permissive default the views already
  consult). The third, `IEventProgramAuthorizationContext` (API, consulted before every
  mutation), is now activated by the claims-backed `EntraAuthorizationContext` — see
  [Phase 3a — securing the API](#phase-3a--securing-the-api) above.
- **Shared `Contracts` assembly**: see the warning above.
