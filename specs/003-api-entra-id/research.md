# Research: Secure Event Programs API with Microsoft Entra ID

Phase 0 output for `003-api-entra-id`. Each item resolves one open question raised by comparing
the source walkthrough (`docs/phase3a-api-entra-id.md`) against the actual Phase 1 codebase and
the constitution.

## R1: Authentication library

**Decision**: `Microsoft.Identity.Web`, `AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"))`.

**Rationale**: Handles Entra ID-specific token validation (issuer/audience/signing-key discovery
via OpenID Connect metadata) and ships `RequiredScopeOrAppPermission`, which accepts either an app
role (`roles` claim, app-only) or a delegated scope (`scp` claim, user sign-in) on the same
attribute — exactly the seam the spec's FR-006 and the constitution's Phase 3b note require. This
matches the source material's own choice.

**Alternatives considered**: Raw `Microsoft.AspNetCore.Authentication.JwtBearer` with hand-written
issuer/audience validation and a custom policy per permission. Rejected — it would need a
hand-rolled equivalent of `RequiredScopeOrAppPermission` to accept both claim types on one
attribute, which is exactly what the library already does correctly; reinventing it adds risk
without adding anything a reader learns from.

## R2: Where the claims-backed authorization context lives, and how it's registered

**Decision**: New class `EntraSample.Events.Api.Security.EntraAuthorizationContext`, implementing
the *existing, unmodified* `IEventProgramAuthorizationContext`. Registered with one additional
Autofac line in `Program.cs`'s existing `ConfigureContainer<ContainerBuilder>` callback,
immediately after `container.RegisterModule(new ServiceModule())` — Autofac resolves the last
registration for a given service, so this line overrides `ServiceModule`'s
`AllowAllAuthorizationContext` registration without editing `ServiceModule.cs`.

**Rationale**:
- *Layer placement*: `EntraAuthorizationContext` depends on `IHttpContextAccessor`, an HTTP-request
  concept. `EntraSample.Events.Services.csproj` has zero ASP.NET Core package references today;
  adding one only to host this one class would be the first HTTP-flavored dependency inside a
  layer whose entire value (per Article IV/IX) is being framework-agnostic business logic. Keeping
  it in `Api` (which already depends on ASP.NET Core, obviously) costs nothing and matches the
  source material's own explicit reasoning for the same choice.
- *Registration point*: Phase 1's `ServiceModule.cs` carries a doc comment saying Phase 3 "changes
  exactly one registration here." Taken literally, that would require the class to be *visible*
  from the Services project — impossible without a project reference from `Services` to `Api`,
  which Article I forbids outright (dependencies flow downward only). Registering the override
  from `Api`'s own composition root (where `RepositoryModule`/`ServiceModule` are already wired)
  is the only direction-respecting option, and Autofac's builder already lives right there in
  `Program.cs`. The stale doc comment in `ServiceModule.cs`/`AllowAllAuthorizationContext.cs` is
  corrected as part of this feature (documentation only).

**Alternatives considered**:
- *Move `IEventProgramAuthorizationContext` itself into `Api`*: rejected — the interface is the
  named seam Article VIII requires to live where the Services layer consumes it; moving it would
  be the exact "reshaping" the article forbids.
- *Register via `builder.Services.AddScoped<...>()` in `Program.cs` instead of Autofac*: rejected —
  the project's composition root is Autofac (`AutofacServiceProviderFactory`); mixing MS-DI
  registrations for a type Autofac already knows about would fight the container rather than
  override it, and Article V calls for registration discipline, not inline scattering.

## R3: Mapping four independent permissions onto a three-flag interface

**Decision**: `IEventProgramAuthorizationContext` is not modified. `EntraAuthorizationContext`
computes:

| Flag | Computed as |
|---|---|
| `CanEdit` | `EventPrograms.Write` present OR `EventPrograms.Cancel` present |
| `CanPublish` | `EventPrograms.Publish` present |
| `CanDelete` | `EventPrograms.Write` present |
| `CurrentUserId` | `oid` claim, else `azp`, else `appid` |

The four independently-grantable permissions the spec requires (FR-003/FR-004) are enforced
*first and authoritatively* by the per-action `[RequiredScopeOrAppPermission]` controller
attribute — that is what actually keeps "can cancel" and "can write" independent from a caller's
point of view. The table above only has to keep the *existing* three-flag service-layer check from
producing a false `403` for a caller the controller attribute already admitted.

**Rationale**: `CancelAsync` was written in Phase 1 against `CanEdit` because Phase 1 had no
concept of a dedicated cancel permission. Adding a fourth flag (`CanCancel`) to the interface to
mirror the app-role table exactly would require changing `EventProgramService.CancelAsync` too —
a direct violation of Article VIII's "no design decision may make Phase 3 require reshaping the
service layer." The OR-based mapping keeps every existing call site correct: a caller only reaches
`CancelAsync` after the controller already required `EventPrograms.Cancel`, so `CanEdit` needs only
the `Cancel` half of the OR to be `true` for that path; a caller only reaches
`CreateAsync`/`UpdateAsync` after the controller required `EventPrograms.Write`, so `CanEdit` needs
only the `Write` half for those paths. The two mutation kinds never actually rely on each other's
half of the flag.

**Alternatives considered**:
- *Add `CanCancel` to the interface*: rejected per Article VIII, as above.
- *Drop the service-layer check for Cancel entirely, relying only on the controller attribute*:
  rejected — it would leave `AllowAllAuthorizationContext`'s test-time behavior inconsistent with
  production (tests would exercise a code path production never takes), and the interface's own
  doc comment promises a check "before every mutation."
- *Map `CanDelete` to a dedicated `EventPrograms.Delete` permission*: rejected — the source
  material's permission table has no such permission; `DELETE` is explicitly grouped under
  `EventPrograms.Write` alongside `POST`/`PUT`. Inventing a fifth permission the spec never asked
  for would be scope creep.

## R4: RFC 7807 bodies for authentication/authorization failures

**Decision**: Register a small `IAuthorizationMiddlewareResultHandler` decorator that, only when
the inner result is a challenge (401) or forbid (403), writes a `ProblemDetails` body matching the
`type`/`title` convention `ProblemDetailsExceptionMiddleware` already uses (`.../unauthorized`,
`.../forbidden`), then delegates to the default handler for everything else (successful
authorization).

**Rationale**: Article VII requires every error response to be Problem Details. Neither
`Microsoft.Identity.Web`'s default 401 nor ASP.NET Core's default 403 from a failed
`RequiredScopeOrAppPermission` check produce a body by default — this is a gap in the source
material, which never mentions response shape for these two cases. Left unaddressed, the API would
have two error shapes: rich Problem Details for domain errors (400/404/409/the existing 403 from
`ForbiddenException`), and empty bodies for authentication/authorization failures — inconsistent
with the one contract the rest of the API already honors.

**Alternatives considered**:
- *Leave the default empty-body 401/403*: rejected — visible constitution violation (Article VII),
  and the very thing Postman's `jwt.ms`/response-body troubleshooting workflow in the source
  material would otherwise have nothing to show for the failure case.
- *Catch it in `ProblemDetailsExceptionMiddleware`*: rejected — that middleware runs *after*
  `UseAuthentication`/`UseAuthorization` in the pipeline and only sees exceptions from controller
  actions; a 401/403 produced by the authorization middleware never reaches it as an exception.

## R5: Route naming

**Decision**: All endpoint references use the real route, `api/event-programs` (hyphenated), and
the real seven actions (`List`, `GetById`, `Create`, `Update`, `Publish`, `Cancel`, `Delete`) on
`EventProgramsController`.

**Rationale**: The source walkthrough uses `api/eventprograms` (no hyphen) throughout — a
documentation drift from the Phase 1 controller's actual `[Route("api/event-programs")]`. Every
concrete example in this plan, data-model.md, contracts/, and quickstart.md uses the real route so
copy-pasted Postman requests work on the first try.

## R6: Integration test authentication strategy

**Decision**: A custom `"Test"` authentication scheme (`TestAuthHandler`) registered only in
`EventsApiFactory.ConfigureTestServices`, issuing a `ClaimsPrincipal` whose `role` claims are
supplied per test. `AllowAllAuthorizationContext` stays registered for tests that don't care about
permission boundaries; tests that do use `TestAuthHandler` role combinations exercise the real
`EntraAuthorizationContext` end to end (real controller attributes, real `EventProgramService`
checks) rather than mocking either layer directly.

**Rationale**: Matches the source material's own recommendation and produces tests that fail if
either the controller attribute *or* the service-layer check regresses — the two-layer defense
this plan relies on (R3) is only actually verified if both layers run in the test. Mocking
`IEventProgramAuthorizationContext` directly in a unit test would verify the service layer alone
and miss the controller attribute entirely, which is where the four permissions are actually kept
independent.

**Alternatives considered**: Mocking `IEventProgramAuthorizationContext` in unit tests only, and
skipping HTTP-level authorization tests altogether. Rejected — it would leave the spec's core
value (User Story 3: fine-grained permission boundaries) unverified by any test that runs the real
pipeline.

## R7: Exposing the bearer scheme in Scalar/OpenAPI

**Decision**: Add a `bearer` HTTP security scheme via an OpenAPI document transformer, as the
source material specifies, so the Scalar UI can attach a token to try-it-out requests.

**Rationale**: Zero-risk, additive, and keeps Scalar usable for manual exploration alongside
Postman without weakening or duplicating Postman's role as the documented verification tool
(spec assumption: verification happens via a generic API-testing tool, not a browser front end —
Scalar here is a convenience, not the tested path).
