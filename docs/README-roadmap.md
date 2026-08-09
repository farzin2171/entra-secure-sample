# Entra ID Secure Sample — Phase Roadmap

A three-phase showcase: an API, an MVC consumer, then Microsoft Entra ID protecting both.

## Solution shape (final state)

```
EntraSample.sln
├── src/
│   ├── EntraSample.Events.Api/          Phase 1  — Web/API layer
│   ├── EntraSample.Events.Services/     Phase 1  — business logic
│   ├── EntraSample.Events.Data/         Phase 1  — repositories + DbContext
│   ├── EntraSample.Events.Domain/       Phase 1  — entities, enums, contracts
│   └── EntraSample.Events.Web/          Phase 2  — MVC consumer
└── tests/
    ├── EntraSample.Events.UnitTests/
    └── EntraSample.Events.IntegrationTests/
```

## Spec Kit feature breakdown

| Feature branch | Phase | Scope |
|---|---|---|
| `001-events-api` | 1 | CRUD API over Event Programs, EF Core InMemory, 4-layer architecture, OpenAPI, no auth |
| `002-events-mvc-client` | 2 | Razor/MVC app consuming the API via typed `HttpClient`, list/detail/create/edit/delete UX |
| `003-entra-id-security` | 3 | Entra ID app registrations, JWT bearer on API, OIDC on MVC, on-behalf-of token flow, role/scope-gated editing |

Run `/speckit.constitution` **once**. Run `/speckit.specify → /speckit.plan → /speckit.tasks → /speckit.implement` once per feature.

## Setup

```bash
uv tool install specify-cli --from git+https://github.com/github/spec-kit.git
specify init entra-secure-sample --ai claude
cd entra-secure-sample
```

Then copy `constitution.md` into `.specify/memory/constitution.md` and the `specs/001-events-api/` folder into place — or paste the prompts in `phase1-prompts.md` and let the agent generate them.

## Why the phase split matters

Each phase is independently demoable. Phase 1 runs with `dotnet run` and Swagger, no tenant needed. Phase 2 adds a UI while auth is still absent — which makes the Phase 3 diff the *entire* security story, clean and reviewable. That diff is the actual teaching artifact of this sample.

## Deferred to Phase 3 (do not build early)

- Any `[Authorize]` attribute
- Any Entra ID client ID, tenant ID, or `Microsoft.Identity.Web` package reference
- Any user/owner concept on `EventProgram`

Phase 1 leaves an `IEventProgramAuthorizationContext` seam (see plan.md) so Phase 3 slots in without reshaping the service layer.
