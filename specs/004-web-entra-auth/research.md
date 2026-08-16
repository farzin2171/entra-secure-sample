# Phase 0 Research: Web Front-End Authentication

**Feature**: `004-web-entra-auth` | **Source**: [spec.md](./spec.md), Phase 3a contracts
(`specs/003-api-entra-id/contracts/`), and the current state of `src/EntraSample.Events.Web` and
`src/EntraSample.Events.Client` on this branch.

No item in the plan's Technical Context was marked `NEEDS CLARIFICATION`; every dependency and
integration choice below has a reasonable default already implied by the existing codebase. This
document exists to make each choice explicit and to correct two assumptions in the earlier hand-written
draft (`docs/phase3b-plan.md`) that predated a close read of the actual Phase 2 seams.

## R1 — Delegated permission source: read the API access token's `roles` claim, not `scp`

**Decision**: `ClaimsUserPermissions` (the claims-backed `IUserPermissions`) derives `CanEdit` /
`CanPublish` / `CanDelete` from the `roles` claim on the **access token acquired for the Event Programs
API** (the same token `ApiTokenHandler` attaches as the bearer token), not from the ID token and not
from the `scp` claim.

**Rationale**: `specs/003-api-entra-id/contracts/permission-model.md` shows each of the four
permissions (`EventPrograms.Read/.Write/.Publish/.Cancel`) is already registered twice on the API app
registration: as an app role (app-only, Phase 3a) and as a delegated scope (Phase 3b, reserved). A
single web app registration requesting a fixed delegated-scope set means every consenting user ends up
with the *same* `scp` value — `scp` cannot distinguish a full-access demo user from a read-only one
without a second app registration or Conditional Access, neither of which this feature should require.
App roles, by contrast, support **per-user or per-group assignment** once each role's "Allowed member
types" is widened from "Applications" to "Applications, Users/Groups" in the Entra ID portal (a
configuration-only change on an existing registration — no API code changes, consistent with the
Non-Goal that this feature does not touch the API). A user assigned only the `Read` and `Write` roles
gets a `roles` claim on their API access token containing exactly those two values, and the API's
existing `[RequiredScopeOrAppPermission]` — which already checks `roles` OR `scp` generically — enforces
the distinction with zero API changes. This is also the mechanism the two demo accounts (spec Acceptance
Scenario 8, `docs/phase3b-tasks.md` T302/T304) depend on to actually differ in what they can do.

**Alternatives considered**:
- *Read `scp` from the ID token*: rejected — the ID token is issued for the Web app's own client ID, not
  the API, so it does not carry the API's role/scope claims at all.
- *A second Entra ID app registration for "read-only" users*: rejected — more moving parts than widening
  an existing app role's assignable member type, and it would need its own client id/secret to manage.
- *Group-membership (`groups`) claims, checked by name*: this is what `docs/phase3b-plan.md` originally
  proposed. Workable, but it invents a second permission vocabulary (Entra ID security groups) alongside
  the one Phase 3a already established (app roles named `EventPrograms.*`). Reusing app roles keeps one
  vocabulary end to end and lets a future admin manage web-user and service-principal access the same
  way.

**Manual follow-up this decision implies** (outside the codebase, for whoever performs
`docs/phase3b-tasks.md` T301–T304): widen each of the four app roles' "Allowed member types" to include
Users/Groups, and assign the two demo accounts accordingly.

## R2 — Token acquisition terminology: delegated user token, not on-behalf-of

**Decision**: `ApiTokenHandler.SendAsync` calls `ITokenAcquisition.GetAccessTokenForUserAsync(scopes)`
(Microsoft.Identity.Web's standard confidential-web-app pattern), reading the current `HttpContext`'s
signed-in user.

**Rationale**: The existing doc comment on `ApiTokenHandler` calls this "on-behalf-of flow," which is
the wrong term for this shape. On-Behalf-Of (OBO) is the flow a *middle-tier API* uses to exchange a
token it received for a token to call a *further* downstream API. Here, the Web app itself performed
the interactive sign-in (authorization code + PKCE) and already holds the user's session; acquiring a
token for the API from that session is a plain delegated "acquire token for user" call, served from
`Microsoft.Identity.Web`'s per-session token cache (`AddInMemoryTokenCaches`) after the first
acquisition. No token exchange of a bearer token already in hand is involved. This is a naming
correction only — the doc comment on `ApiTokenHandler` should be updated when its body is implemented
(tracked as a task, not a design decision with alternatives).

## R3 — Selective authorization via explicit attributes, not a global fallback policy

**Decision**: `Index` and `Details` on `EventProgramsController` keep (or gain) explicit
`[AllowAnonymous]`; `Create`, `Edit`, `Publish`, `Cancel`/`CancelConfirmed`, `Delete`/`DeleteConfirmed`
carry `[Authorize]`. No `RequireAuthenticatedUser` fallback policy is registered globally.

**Rationale**: A global fallback policy is one line shorter but gates every action by default, which
would make anonymous browsing (spec User Story 1, FR-004) an exception carved out per-action instead of
the default it needs to be — and it would hide, in `Program.cs`, a decision the controller should state
about itself. Explicit attributes on both the anonymous and the protected actions make the intent
readable at the action, matching how `EventProgramsController`'s existing XML doc comments already
describe per-action behavior.

**Alternatives considered**: Global `RequireAuthenticatedUser` fallback + per-action
`[AllowAnonymous]` — rejected for the reason above; also slightly riskier, since forgetting one
`[AllowAnonymous]` silently locks a page instead of silently leaving one unprotected.

## R4 — Forbidden handling gets a data-preserving hook; no new `ApiResult` outcome is needed

**Decision**: `ApiResult.IsForbidden` and `ApiResult.IsUnavailable` already exist (added in Phase 2,
unreachable until now) and need no change. `ApiResultExtensions.ToActionResult` gains an optional
`onForbidden` callback, parallel to the existing `onConflict` callback, so call sites that need to
redisplay a form with entered values intact (FR-317) can do so; call sites that don't supply one keep
today's default (`403` + the generic `AccessDenied` view).

**Rationale**: The earlier draft plan (`docs/phase3b-plan.md`, decision D6) assumed a `Forbidden` outcome
needed to be added to `ApiResult` "additively." Reading `src/EntraSample.Events.Client/ApiResult.cs`
shows it is already there, along with `Unavailable` (covering network failure, timeout, and 5xx — which
also resolves what would otherwise be a spec gap around non-401/403 API failures). The actual gap is one
level up: `ToActionResult`'s `Forbidden` arm has no way to carry a message back to the *current* page
with the user's input preserved, which is exactly what FR-317 requires for `Publish`/`Edit`/etc.

**Alternatives considered**: Route `Forbidden` through the existing `onConflict` callback (both take a
message and land back on a page) — rejected because it would blur two semantically different outcomes
(a state conflict from a 409 vs. a permission denial from a 403) behind one parameter name, which the
next reader would have to reverse-engineer from call sites.

## R5 — Real end-to-end sign-in is manual; Playwright is not extended for authenticated flows

**Decision**: `EntraSample.Events.Web.UiTests` (Playwright, real `dotnet run` processes) keeps its
current anonymous-scenario coverage unmodified as a regression gate. No new Playwright test drives an
interactive Entra ID sign-in. Manual verification of the real sign-in flow (spec Acceptance Scenarios
2/3/6/9) is a runbook, exercised against the real tenant.

**Rationale**: `SampleAppsFixture` starts the real API and Web processes over real HTTP specifically so
Playwright scenarios reflect production wiring — but it does not, and should not, stand up a real Entra
ID tenant. Driving Entra ID's hosted sign-in page from Playwright would mean either scripting a live
tenant's credentials into CI (a secret-handling and reliability problem for a teaching sample, and
explicitly against FR-319's "no secret in the tree") or standing up a mock STS, which is disproportionate
plumbing for a sample whose Constitution (Article IX) already accepts that Phase 3 requires a tenant and
documents it rather than automates around it.

**Alternatives considered**: A mock/local OpenID Provider swapped in for the E2E suite — rejected as
scope creep for this feature; the in-process `WebApplicationFactory` + test authentication scheme
(`tests/EntraSample.Events.Web.UnitTests`) already gives full coverage of the signed-in/signed-out
branching logic without a tenant, which is what the automated suite is for. The Playwright suite's job
here is narrower: prove the anonymous experience Phase 2 built still works unmodified.

## R6 — Claim reading stays in one place

**Decision**: `ClaimsPrincipalExtensions` (new, in `Web/Authentication/`) exposes `Initials()` and
`AccountName()` as extension methods on `ClaimsPrincipal`. `ClaimsUserPermissions` reads the API access
token's `roles` claim (R1) directly, since that claim is not on `HttpContext.User` and is a distinct
concern from the identity-display claims.

**Rationale**: FR-015 requires claim reading to happen in one named place, and views must not index into
the claims collection directly. Two small, single-purpose readers (`ClaimsPrincipalExtensions` for
display, `ClaimsUserPermissions` for authorization-adjacent gating) satisfy that without conflating "how
do we show this person's name" with "what does the API say this person may do."

**Alternatives considered**: Add `Initials`/`AccountName` to `IUserPermissions` directly — rejected;
`IUserPermissions` is Phase 2's permission-gating seam (`CanEdit`/`CanPublish`/`CanDelete`, plus the
`DisplayName` it already carries for `_UserNav`'s tooltip). Folding initials derivation into it would
mix identity display with authorization and make the existing `AllowAllUserPermissions` a strange
place to also define what "no name claims present" initials look like for an anonymous default.

## R7 — Known limitation carried over from Phase 2, not fixed here

`EventProgramDetailsViewModel` already computes `CanCancel` from `permissions.CanPublish` (Publish and
Cancel share one UI gate), even though the API enforces `EventPrograms.Publish` and `EventPrograms.Cancel`
as independently-grantable permissions (Phase 3a, FR-004). A user assigned exactly one of the two would
see a control the API would refuse, or not see one it would allow — a courtesy-only cosmetic mismatch
(FR-318 already says hidden controls are never the enforcement point). Fixing it would mean widening
`IUserPermissions` and touching a Phase 2 view model the Constitution's design intent ("Phase 3 changes a
registration, not every view") deliberately avoids reopening. Documented here rather than silently
worked around; the two demo accounts in `docs/phase3b-tasks.md` T301–T304 are full-access and
read-only, which does not exercise this edge, so it does not block this feature.
