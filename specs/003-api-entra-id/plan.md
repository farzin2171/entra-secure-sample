# Implementation Plan: Secure Event Programs API with Microsoft Entra ID

**Branch**: `003-api-entra-id` | **Date**: 2026-08-11 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/003-api-entra-id/spec.md`
**Source material**: `docs/phase3a-api-entra-id.md` (Phase 3a walkthrough — Entra ID portal steps,
`Microsoft.Identity.Web` wiring, Postman verification). This plan reconciles that walkthrough
against the actual Phase 1 codebase (route is `api/event-programs`, not `api/eventprograms`; the
real `IEventProgramAuthorizationContext` shape is `CanEdit`/`CanPublish`/`CanDelete`/`CurrentUserId`,
not the `IsAuthenticated`/`ActorId`/`ActorName` shape sketched in the walkthrough) and calls out
where it deviates and why.

## Summary

Protect the existing Event Programs API with Microsoft Entra ID app-only authentication (OAuth2
client credentials flow) so that every endpoint requires a valid token, and each of four
independently-grantable app permissions (`EventPrograms.Read`, `.Write`, `.Publish`, `.Cancel`) —
mirrored as both an app role and a same-named delegated scope for the Phase 3b seam — gates its
own slice of the API. Technically: `Microsoft.Identity.Web` JWT bearer authentication in the `Api`
project only, a `FallbackPolicy` requiring an authenticated user, per-action
`[RequiredScopeOrAppPermission]` attributes as the authoritative gate, and a new
`EntraAuthorizationContext` that activates the Phase 1 seam (`IEventProgramAuthorizationContext`)
without changing its shape, so `EventProgramService`, the controller's method bodies, and the
repository stay untouched (Constitution Article VIII). Verified from Postman, not a browser.

## Technical Context

**Language/Version**: C# / .NET 10 (ASP.NET Core)
**Primary Dependencies**: `Microsoft.Identity.Web` (JWT bearer validation + `RequiredScopeOrAppPermission`), existing `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore` (extended with a bearer security scheme)
**Storage**: N/A — no change to persistence; EF Core InMemory remains exactly as Phase 1 left it
**Testing**: xUnit + FluentAssertions (existing); `WebApplicationFactory` integration tests gain a `Test` authentication scheme (`TestAuthHandler`) so they stay green under `FallbackPolicy`; NetArchTest (existing suite, no new rules needed — nothing crosses a layer boundary)
**Target Platform**: Same cross-platform ASP.NET Core web service (`dotnet run`); Microsoft Entra ID tenant required for real tokens (Postman is the only client for this phase)
**Project Type**: Web service (API only — this is still Phase 3a; the Phase 2 web client is unaffected and untouched)
**Performance Goals**: No new targets — JWT validation is in-process and adds negligible latency; existing Phase 1 targets (SC-004 there) still hold
**Constraints**: Every endpoint requires a valid Entra ID token (spec FR-001); the four permissions are enforced independently (FR-004); no admin-management UI is built — grants happen entirely in the Entra ID portal (spec Clarification 1); a revoked permission may keep working until the caller's existing token naturally expires — no real-time revocation check (spec Clarification 2); the Phase 1 seam's shape does not change, so Phase 3b (delegated/user sign-in) is a registration swap, not a redesign (Constitution Article VIII); secrets never committed — the Postman client secret and tenant/client IDs are environment/user-secrets only
**Scale/Scope**: Same seven endpoints as Phase 1; two new Entra ID app registrations (the API, and a Postman daemon client) plus a second Postman client for the read-only 403 demonstration; one new class (`EntraAuthorizationContext`) and one new authorization-result handler in the `Api` project; zero new projects

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Article | Gate | Compliance |
|---|---|---|
| I — Four-layer architecture | Dependencies flow downward only | PASS — all new code lives in `Api`; `EntraAuthorizationContext` implements the existing Services-layer interface but is registered from `Api`'s composition root, so `Api → Services` stays the only new edge, in the allowed direction |
| I, addendum — Shared Contracts | `Web` never references a server assembly | PASS — this feature touches `Api` and `Services`' DI registration only; `Contracts`, `Client`, and `Web` are untouched |
| II — DbContext containment | `ApplicationDbContext` only in `.Data` | PASS — no change to `.Data` at all |
| III — Repository pattern | Entities persist via repository interfaces | PASS — unaffected |
| IV — Service layer ownership | Controllers inject service interfaces only | PASS — `EventProgramsController` still injects only `IEventProgramService`; the new `[Authorize]`/`[RequiredScopeOrAppPermission]` attributes are declarative metadata, not an injected dependency |
| V — Registration discipline | Module-based registration, no scattered inline `AddScoped` | PASS — the one registration swap (`AllowAllAuthorizationContext` → `EntraAuthorizationContext`) happens in `Program.cs`'s existing Autofac `ConfigureContainer` callback, in the same place `RepositoryModule`/`ServiceModule` are already registered — see research.md R2 for why it is not moved into `ServiceModule` itself |
| VI — Verifiable architecture | Architecture test suite gates the build | PASS — no new cross-layer references are introduced, so the existing NetArchTest suite needs no new rules and must stay green unmodified |
| VII — Contract-first API | DTOs, RFC 7807, precise status codes | PASS with one addition — default ASP.NET Core 401/403 responses have no body; research.md R4 adds a small `IAuthorizationMiddlewareResultHandler` so authentication/authorization failures emit the same ProblemDetails shape as every other error |
| VIII — Security seam | Named seam activated, no reshaping | PASS — `IEventProgramAuthorizationContext` keeps its Phase 1 shape (`CanEdit`, `CanPublish`, `CanDelete`, `CurrentUserId`); `EventProgramService`, `EventProgramsController`'s method bodies, and every repository are unchanged; `AllowAllAuthorizationContext` is kept (spec assumption: integration tests still need a permissive default) |
| IX — Demonstrability | `dotnet run`, zero deps, clarity | PASS for local `dotnet test` (InMemory, `Test` auth scheme, zero external calls); the *demo* additionally requires a real Entra ID tenant and Postman — documented as a Phase 3a-only exception in quickstart.md, matching how Phase 2's Playwright suite was kept opt-in |
| X — Conventions | Branch/commit conventions, artifacts first | PASS — feature branch `003-api-entra-id`; spec/plan committed before implementation |

**Initial check: PASS.** The one deviation from a literal reading of Phase 1's plan.md
(`EntraAuthorizationContext` is *not* wired inside `ServiceModule.cs`, contradicting that file's
own doc comment) is a documentation correction, not a constitution violation — Article VIII's
actual requirement (no reshaping of `EventProgramService`, the controller, or the repository) is
met either way. See research.md R2. **Post-design re-check: PASS** — see below the design
sections.

## Project Structure

### Documentation (this feature)

```text
specs/003-api-entra-id/
├── plan.md                          # This file (/speckit-plan command output)
├── research.md                      # Phase 0 output (/speckit-plan command)
├── data-model.md                    # Phase 1 output (/speckit-plan command)
├── quickstart.md                    # Phase 1 output (/speckit-plan command)
├── contracts/                       # Phase 1 output (/speckit-plan command)
│   ├── permission-model.md          # Endpoint → permission → app role / scope mapping
│   └── error-responses.md           # 401/403 ProblemDetails shape (new for this feature)
└── tasks.md                         # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
src/
├── EntraSample.Events.Api/                         CHANGED
│   ├── Program.cs                                  + AddMicrosoftIdentityWebApi, FallbackPolicy,
│   │                                                  authorization result handler, bearer scheme
│   │                                                  for Scalar, EntraAuthorizationContext registration
│   ├── appsettings.json                             + "AzureAd" section (tenant/client id, no secret)
│   ├── Controllers/EventProgramsController.cs      + [Authorize] + [RequiredScopeOrAppPermission]
│   │                                                  per action (attributes only — method bodies
│   │                                                  and constructor unchanged)
│   └── Security/                                    NEW
│       ├── EntraAuthorizationContext.cs             Implements the existing IEventProgramAuthorizationContext
│       └── ProblemDetailsAuthorizationResultHandler.cs  Emits RFC 7807 bodies for 401/403 (Article VII)
└── EntraSample.Events.Services/                     UNCHANGED — IEventProgramAuthorizationContext,
                                                       AllowAllAuthorizationContext, EventProgramService,
                                                       and ServiceModule keep their Phase 1 shape

tests/
├── EntraSample.Events.IntegrationTests/             CHANGED
│   ├── EventsApiFactory.cs                          + ConfigureTestServices: "Test" auth scheme,
│   │                                                  AllowAllAuthorizationContext override
│   ├── Support/TestAuthHandler.cs                   NEW — issues a principal with a configurable
│   │                                                  set of role claims per test
│   └── AuthorizationTests.cs                        NEW — anonymous → 401, wrong-role → 403,
│                                                       per-permission → success, matching spec's
│                                                       four user stories
├── EntraSample.Events.UnitTests/                    UNCHANGED — no service-layer logic changed
└── EntraSample.Events.ArchitectureTests/            UNCHANGED — no new cross-layer references
```

**Structure Decision**: Everything lives in the `Api` project plus test-only additions, matching
the source material's framing ("Everything below lands in the Api project only"). No new source
project, no change to `Services`, `Data`, `Domain`, `Contracts`, `Client`, or `Web` — this keeps
the diff additive and readable, and keeps the Phase 2 web client (which has no auth of its own yet)
completely unaffected.

## Design Highlights

### Permission model: four independent claims, one interface, zero reshaping

The spec (FR-003/FR-004) requires View, Manage (create/modify/remove), Publish, and Cancel to be
independently grantable. The *authoritative* gate for that independence is the controller
attribute, not the Services-layer interface:

```csharp
[HttpGet]
[RequiredScopeOrAppPermission(AcceptedScope = ["EventPrograms.Read"], AcceptedAppPermission = ["EventPrograms.Read"])]
public Task<ActionResult<PagedResponse<EventProgramResponse>>> List(...) => ...;

[HttpPost]
[RequiredScopeOrAppPermission(AcceptedScope = ["EventPrograms.Write"], AcceptedAppPermission = ["EventPrograms.Write"])]
public Task<ActionResult<EventProgramResponse>> Create(...) => ...;

// Update, Delete → same "EventPrograms.Write" attribute
// Publish        → "EventPrograms.Publish"
// Cancel          → "EventPrograms.Cancel"
```

This is what makes FR-004 (Cancel independent of Write) true even though the *existing* Phase 1
seam only has three flags and no dedicated "cancel" flag — `CancelAsync` was written in Phase 1 to
check `CanEdit`. Reshaping that interface to add a fourth flag would touch `EventProgramService`
and violate Article VIII. Instead, `EntraAuthorizationContext` computes the existing flags from
the token's claims so the *existing* checks stay correct for callers that only reached this code
path because the controller attribute already let them through:

```csharp
public bool CanEdit    => HasPermission("EventPrograms.Write") || HasPermission("EventPrograms.Cancel");
public bool CanPublish => HasPermission("EventPrograms.Publish");
public bool CanDelete  => HasPermission("EventPrograms.Write");
```

Walking through why this is sound rather than a loophole: a caller reaches `EventProgramService`
only after the controller attribute for that specific action already required the specific
permission for that action (e.g., `/cancel` requires `EventPrograms.Cancel`). `CanEdit` is only
*read* by `CreateAsync`/`UpdateAsync`/`CancelAsync`. For Create/Update the controller already
required `Write`, so `CanEdit` being `true` needs only the `Write` half of the `||`. For Cancel the
controller already required `Cancel`, so `CanEdit` needs only the `Cancel` half. The two mutation
paths never see each other's permission, even though they share one boolean — the controller
attribute is what actually keeps them independent; the service-layer check is the second,
redundant layer of defense the interface's doc comment always promised ("consults this context
before every mutation"), unchanged in shape. `CanDelete` maps to `Write` because the source
material's permission table has no separate delete permission — `DELETE` is grouped under
`EventPrograms.Write` alongside `POST`/`PUT`.

`CurrentUserId` resolves `oid` (delegated, Phase 3b) → `azp` (app-only) → `appid` (v1 token
fallback), exactly as the source material specifies — this property already exists on the
interface and needs no reshaping either.

### Where `EntraAuthorizationContext` is registered

`EntraAuthorizationContext` lives in `Api/Security/` (not `Services/Authorization/`) because it
depends on `IHttpContextAccessor` — an HTTP-request concept the Services layer has never
referenced (`EntraSample.Events.Services.csproj` has no ASP.NET Core package reference today, and
this feature does not add one). It still implements `IEventProgramAuthorizationContext`, so it can
be registered against that interface. The registration is one line added to `Program.cs`'s
existing Autofac `ConfigureContainer` callback, immediately after `ServiceModule` is registered —
Autofac's last-registration-wins resolution means this line, and only this line, decides which
implementation `EventProgramService` receives:

```csharp
container.RegisterModule(new ServiceModule());
container.RegisterType<EntraAuthorizationContext>()
    .As<IEventProgramAuthorizationContext>()
    .InstancePerLifetimeScope();
```

`AllowAllAuthorizationContext` is left registered inside `ServiceModule` and is not deleted — the
spec's own testing story (and the constitution's note that "the integration test suite needs it")
both depend on it remaining the default for anything that does not explicitly override it.

### Closing the RFC 7807 gap the source material doesn't cover

`Microsoft.Identity.Web`'s default 401 (no/invalid token) and ASP.NET Core's default 403
(`RequiredScopeOrAppPermission` failure) both write a bare status code with no response body.
Article VII requires every error to be a Problem Details body. A small
`IAuthorizationMiddlewareResultHandler` wraps the default handler and, only on challenge/forbid,
writes the same `ProblemDetails` shape `ProblemDetailsExceptionMiddleware` already uses for 403
`ForbiddenException` — same `type`/`title` convention, `.../unauthorized` and `.../forbidden`. This
is additive (one new class, registered once in `Program.cs`) and touches nothing the source
material describes.

### Keeping integration tests green

`AuthorizationTests.cs` adds the negative cases the source material calls "the tests that actually
demonstrate Phase 3 works": anonymous → 401, authenticated-but-wrong-role → 403 on the specific
action that role lacks, per-permission caller → success on exactly the actions their role grants
and denial on the rest — directly exercising the spec's four user stories. `TestAuthHandler` builds
a `ClaimsPrincipal` with whatever `role` claims each test supplies, so "read-only client" and
"fully-permissioned client" are just different handler configurations, not different hosts.

## Post-Design Constitution Re-Check

PASS — data-model.md and contracts/ introduce one new Api-layer class beyond what research.md R1
already covers (`ProblemDetailsAuthorizationResultHandler`, R4) and confirm no project reference
changes anywhere. `Services`, `Data`, `Domain`, `Contracts`, `Client`, and `Web` remain exactly as
Phase 1/2 left them.

## Risks

- **The source material's own sketch of `EntraAuthorizationContext` doesn't compile against the
  real interface.** (It shows `IsAuthenticated`/`ActorId`/`ActorName`; the real interface is
  `CanEdit`/`CanPublish`/`CanDelete`/`CurrentUserId`.) This plan uses the real interface throughout;
  anyone implementing from the walkthrough alone would hit a compile error at this exact spot —
  worth calling out during the demo as "the doc was written before the code," not a bug.
- **Client-credentials tokens are not revocable in real time** (spec Clarification 2). A demo that
  revokes a role in the portal and immediately re-calls the API with the old token will still
  succeed until that token expires (typically up to an hour). The demo script should acquire a
  fresh token after any permission change, or explicitly narrate this as expected behavior.
- **Admin consent is entirely manual** (spec Clarification 1) and is the single most common demo
  failure the source material calls out: a token with no `roles` claim means consent wasn't
  granted, not that the API is misconfigured.

## Phase Gate

Phase 3a is done when `dotnet test` passes all three test projects (including the new
`AuthorizationTests`) using the `Test` auth scheme with zero external calls, and — separately, with
a real Entra ID tenant — every Postman scenario in quickstart.md returns the status code the spec's
success criteria promise (SC-001 through SC-004), including the 403-vs-200 side-by-side
demonstration.

## Complexity Tracking

*No constitution violations — table intentionally empty. The one addition beyond the source
material (`ProblemDetailsAuthorizationResultHandler`) is required by an existing article (VII),
not a new exception to it.*
