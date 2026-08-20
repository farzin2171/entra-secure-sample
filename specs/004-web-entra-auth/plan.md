# Implementation Plan: Web Front-End Authentication

**Branch**: `004-web-entra-auth` | **Date**: 2026-08-13 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/004-web-entra-auth/spec.md`

**Note**: This template is filled in by the `/speckit-plan` command. See
`.specify/templates/plan-template.md` for the execution workflow.

## Summary

The web application (feature `002-events-web-client`) currently calls the Event Programs API
anonymously through a typed `Client` project, and every seam Phase 3b needs was deliberately left in
place by Phase 2 as a permissive placeholder. This phase does not add new architecture — it **activates
three existing seams**:

1. `EntraSample.Events.Client.Authentication.ApiTokenHandler` (a `DelegatingHandler` that currently
   forwards requests untouched) starts acquiring a delegated access token for the signed-in user and
   attaching it as a bearer token.
2. `EntraSample.Events.Web.Security.IUserPermissions` (currently always `AllowAllUserPermissions`) gets
   a claims-backed implementation, registered in `WebModule` in place of the permissive default.
3. `Views/Shared/_UserNav.cshtml` (currently a static "Not signed in" placeholder reserved by Phase 2)
   becomes the real sign-in/sign-out control.

On top of that, the web app adds OpenID Connect sign-in via `Microsoft.Identity.Web` /
`Microsoft.Identity.Web.UI`, applies `[Authorize]`/`[AllowAnonymous]` selectively on
`EventProgramsController`, and gives `ApiResultExtensions.ToActionResult` a `Forbidden` handling path
that preserves form data (the one small extension the existing `ApiResult.IsForbidden` /
`ApiResult.IsUnavailable` outcomes did not yet need, because nothing could produce them before this
phase).

## Technical Context

**Language/Version**: C# 14, .NET 10
**Primary Dependencies**: `Microsoft.Identity.Web`, `Microsoft.Identity.Web.UI` (added to
`EntraSample.Events.Web` only); no new package in `Client`, `Contracts`, `Services`, `Data`, or `Domain`.
**Storage**: N/A — this feature persists nothing; the token cache is in-process memory
(`AddInMemoryTokenCaches`), explicitly documented as unsuitable for production.
**Testing**: xUnit + FluentAssertions (existing `EntraSample.Events.Web.UnitTests`, extended with a
`WebApplicationFactory`-hosted test authentication scheme); NetArchTest (existing
`EntraSample.Events.ArchitectureTests`, extended with one new rule); Playwright
(existing `EntraSample.Events.Web.UiTests`) is **not** extended for authenticated flows — see
research.md R5 for why.
**Target Platform**: ASP.NET Core 10 web app, Windows/Linux, HTTPS on a pinned local port.
**Project Type**: Web application (existing multi-project solution: `Api`, `Services`, `Data`, `Domain`,
`Contracts`, `Client`, `Web`). No new project is added.
**Performance Goals**: Unchanged from Phase 2 — this feature adds one token-acquisition call
(typically cache-served) per outbound API request; no new performance target is introduced.
**Constraints**: All new/changed code lives in `EntraSample.Events.Web`, plus one additive change in
`EntraSample.Events.Client` (`ApiTokenHandler.SendAsync`, `ApiResult`'s existing `Forbidden`/
`Unavailable` outcomes are already present and unchanged). `Services`, `Data`, and `Domain` are
untouched, enforced by an architecture test (FR-023).
**Scale/Scope**: One feature branch; ~7 new/changed source files in `Web`, 1 changed file in `Client`,
plus their tests. No database, no new external service beyond the Entra ID tenant already registered
for Phase 3a.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Article | Status | Note |
|---|---|---|
| I — Layer boundaries / Shared Contracts | Pass | All new code in `Web`; the one `Client` change (`ApiTokenHandler` body, already-existing `Forbidden`/`Unavailable` outcomes) is additive and stays inside the HTTP-boundary seam Phase 2 built for exactly this. `WebLayerRules.WebTypes_DependOnNoServerAssembly` already guards this and needs no change. |
| II — DbContext Containment | Pass | Not touched. |
| III — Repository Pattern | Pass | Not touched. |
| IV — Service Layer Ownership | Pass | `EventProgramsController` already injects `IEventProgramApiClient` and `IUserPermissions` (interfaces only); this phase swaps `IUserPermissions`'s registration, not the controller's dependencies. |
| V — Registration Discipline | Pass | The new `IUserPermissions` implementation is registered in `WebModule.cs` (Autofac), matching the existing pattern; `Microsoft.Identity.Web`'s own registration goes through `IServiceCollection` in `Program.cs`, which is where `IHttpClientFactory` already lives (Phase 2's own precedent, research R9 in `docs/phase3b-plan.md`). |
| VI — Verifiable Architecture | Pass, extended | `WebLayerRules.cs` already asserts `Web` has no server-assembly or EF Core dependency. This phase adds one rule: `Services`, `Data`, and `Domain` reference no `Microsoft.Identity.*` assembly (FR-023), mirroring the existing `WebSliceAssemblies_ReferenceNoEfCoreAssembly` belt-and-braces pattern. |
| VII — Contract-First API | Pass | The Event Programs API's contracts (`specs/003-api-entra-id/contracts/`) are unchanged; this feature is a consumer, not a producer, of that contract. |
| VIII — Security Is a Phase | Pass | This is that phase, delegated half. Phase 1/2's named seams (`IUserPermissions`, `ApiTokenHandler`, `_UserNav`) are activated exactly as designed, with no reshaping. |
| IX — Demonstrability | Pass (post-amendment) | Article IX was amended to v1.2.0 (see constitution amendment log) specifically to allow this phase to require an Entra ID tenant; `dotnet run` with zero external dependencies still holds through the pre-Phase-3 tag. |
| X — Commits and Branches | Pass | Branch `004-web-entra-auth` follows the existing feature-branch convention; artifacts (`spec.md`, `plan.md`, `tasks.md`) are committed before implementation, per Article X. |

No unjustified violations. Complexity Tracking is not needed.

## Project Structure

### Documentation (this feature)

```text
specs/004-web-entra-auth/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   └── forbidden-handling.md
└── tasks.md             # Phase 2 output (/speckit-tasks command — NOT created by /speckit-plan)
```

### Source Code (repository root)

This is the existing multi-project ASP.NET Core solution from features `001`–`003`. No new project is
added; the layout below shows only what this feature touches.

```text
src/EntraSample.Events.Web/
├── Program.cs                                   (modified — auth pipeline, Razor Pages)
├── EntraSample.Events.Web.csproj                (modified — two new package refs)
├── Authentication/
│   ├── AzureAdOptions.cs                         (new — bound + validated at startup)
│   ├── EventProgramsApiOptions.cs                (new — bound + validated at startup)
│   └── ClaimsPrincipalExtensions.cs              (new — Initials()/AccountName(), FR-015)
├── Security/
│   ├── IUserPermissions.cs                       (unchanged — the existing seam)
│   ├── AllowAllUserPermissions.cs                (unchanged — kept for reference/tests)
│   └── ClaimsUserPermissions.cs                  (new — the claims-backed implementation)
├── Modules/
│   └── WebModule.cs                              (modified — registration swap)
├── Controllers/
│   └── EventProgramsController.cs                (modified — attributes only)
├── Infrastructure/
│   └── ApiResultExtensions.cs                    (modified — onForbidden hook, FR-317)
├── Views/Shared/
│   ├── _Layout.cshtml                            (unchanged — already renders _UserNav)
│   └── _UserNav.cshtml                           (modified — real sign-in/out control)
├── wwwroot/css/site.css                          (modified — avatar styling)
└── Properties/launchSettings.json                (unchanged — port 7002 already pinned, FR-321)

src/EntraSample.Events.Client/
└── Authentication/ApiTokenHandler.cs             (modified — SendAsync body only)

tests/EntraSample.Events.Web.UnitTests/
├── Authentication/ClaimsPrincipalExtensionsTests.cs   (new)
├── Security/ClaimsUserPermissionsTests.cs             (new)
├── Infrastructure/ApiResultExtensionsTests.cs         (extended — Forbidden path)
├── Infrastructure/WebAppFixture.cs                    (extended — test auth scheme hook)
└── Controllers/AuthenticationFlowTests.cs             (new)

tests/EntraSample.Events.ArchitectureTests/
└── WebLayerRules.cs                              (extended — one new rule, FR-023)

tests/EntraSample.Events.Web.UiTests/
└── (unchanged — anonymous scenarios re-verified as a regression gate, no new authenticated coverage)
```

**Structure Decision**: Existing five-and-a-half-layer solution (`Domain` → `Data` → `Services` → `Api`,
plus `Contracts` and `Client`/`Web` on the HTTP side). This feature is entirely additive within `Web`,
with one small additive change inside `Client`'s pre-built seam. No new project, no new top-level
directory.

## Complexity Tracking

*Not applicable — no Constitution Check violation.*
