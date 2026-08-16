# Tasks: Web Front-End Authentication

**Feature Branch**: `feature/004-web-entra-auth`
**Spec**: `phase3b-spec.md` · **Plan**: `phase3b-plan.md`

`[P]` marks tasks that can run in parallel with their siblings. Tasks are ordered so that the suite
is green at every commit boundary.

## Prerequisites (manual, outside the codebase)

- **T300** Amend the constitution to v1.2.0 with the Article IX addendum from the plan, and log it.
  Do this before `/speckit.plan`.
- **T301** Register `EntraSample.Events.Web` in Entra ID per the plan's table. Record client id,
  tenant id, and secret expiry in the demo runbook.
- **T302** Grant the three delegated API permissions and grant admin consent.
- **T303** Add the `given_name`, `family_name`, and `email` optional claims to the ID token.
- **T304** Create the second demo account with read-only access, and verify in `jwt.ms` that its
  token lacks the publish scope.
- **T305** Confirm the Phase 2 and Phase 3a test suites are green on the branch point. Nothing below
  starts until they are.

## Setup

- **T306** Add `Microsoft.Identity.Web` and `Microsoft.Identity.Web.UI` to the web project only.
- **T307** Pin the web application's HTTPS port to 7002 in `launchSettings.json` (FR-321).
- **T308** [P] Add the `AzureAd` and `EventProgramsApi` sections to `appsettings.json` with no secret
  values, and set `AzureAd:ClientSecret` via `dotnet user-secrets` (FR-319).
- **T309** [P] Add `ApiOptions` with data annotations, bind it with `ValidateOnStart`, so a missing
  key fails at startup naming the key (FR-320).

## Architecture and regression gates first

- **T310** NetArchTest: no type in `Services`, `Data`, or `Domain` references any
  `Microsoft.Identity.*` or `Microsoft.AspNetCore.Authentication.*` type (FR-323). Write it now so it
  fails loudly if a later task drifts.
- **T311** Run the full Phase 1 and Phase 2 suites unmodified and record that they pass. This is the
  baseline FR-324 is measured against.

## Authentication pipeline

- **T312** In `Program.cs`, add `AddMicrosoftIdentityWebApp` bound to the `AzureAd` section, with
  `EnableTokenAcquisitionToCallDownstreamApi` over the configured scopes and
  `AddInMemoryTokenCaches` (FR-301, FR-307, FR-310).
- **T313** Add `AddMicrosoftIdentityUI` to the MVC builder and `AddRazorPages` / `MapRazorPages`, so
  the framework sign-in and sign-out endpoints resolve (FR-302).
- **T314** Insert `UseAuthentication` before `UseAuthorization` in the pipeline, and verify ordering
  with a test that an anonymous request to a protected route yields a redirect rather than a 403.
- **T315** Configure `SignedOutCallbackPath` and register the front-channel logout path so sign-out
  ends the Entra ID session as well as the cookie (FR-303).
- **T316** Add a comment above `AddInMemoryTokenCaches` naming `AddDistributedTokenCaches` as the
  production replacement, and the matching README line (D5).
- **T317** Log the effective redirect URI once at startup, to make `AADSTS50011` diagnosable in
  seconds rather than minutes.

## Authorization surface

- **T318** Put `[Authorize]` on the create, edit, publish, cancel, and delete actions of
  `EventProgramsController`, and explicit `[AllowAnonymous]` on `Index` and `Details` (FR-304, D1).
- **T319** Add `[AuthorizeForScopes(ScopeKeySection = "EventProgramsApi:Scopes")]` to the controller
  (FR-309, D3).
- **T320** [P] Add `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]` to
  authenticated actions, or an equivalent middleware rule, so Back does not resurface an
  authenticated page (FR-306).

## Token attachment

- **T321** Add `UserAccessTokenHandler : DelegatingHandler` that acquires a user token for the
  configured scopes and sets the bearer header (FR-308, D2).
- **T322** Register it on the typed client's `HttpClient` with `AddHttpMessageHandler`, and remove any
  Phase 2 code path that constructed the client without it.
- **T323** Extend `ApiResult` in the `Client` project with a `Forbidden` outcome, mapped from 403,
  additively so no Phase 2 call site changes (FR-317, D6).
- **T324** Map 401 from the API to a re-challenge rather than a generic error (FR-316).
- **T325** Surface `Forbidden` in the controller as a `TempData` message stating the account lacks
  permission, redisplaying the current view with entered values intact (FR-317).

## Identity display

- **T326** `ClaimsPrincipalExtensions.Initials()` with the full fallback ladder: given+family →
  display name two-token → display name single-token → `?` (FR-311, FR-312, FR-315, D4).
- **T327** [P] `_LoginPartial.cshtml`: signed-out state renders a **Sign in** link to the
  `MicrosoftIdentity` area; signed-in state renders the initials control, a dropdown showing display
  name and account name, and **Sign out** (FR-313, FR-314).
- **T328** [P] Avatar styling in `site.css` — circular, fixed size, high contrast, legible at
  projector distance.
- **T329** Render the partial in `_Layout.cshtml` in the header position.
- **T330** [P] Hide write controls on `Index` and `Details` when no user is signed in, with a comment
  stating this is presentation only and the API is the enforcement point (FR-318).

## Tests

- **T331** `TestAuthenticationHandler` plus a `WebApplicationFactory` fixture that swaps the OIDC
  scheme and stubs `ITokenAcquisition`, so no test contacts a tenant.
- **T332** Unit tests for `Initials()` covering every branch, including empty, whitespace-only, and
  single-character names. Assert it never returns an empty string.
- **T333** Integration: anonymous request to the list page returns 200 and contains the sign-in
  control and no write controls (scenario 1).
- **T334** Integration: anonymous request to the create page returns a challenge redirect
  (scenario 2), and the return URL round-trips to the create page (scenario 3).
- **T335** [P] Integration: a signed-in principal with name claims renders exactly two initials;
  one with only a display name renders non-empty initials (scenarios 4, 5).
- **T336** [P] Integration: the outbound stub handler asserts a bearer header is present on every
  API call the controller makes (FR-308).
- **T337** Integration: a stubbed 403 produces the permission message and preserves form input
  (scenario 8).
- **T338** [P] Integration: a stubbed 401 produces a challenge, not an error page (FR-316,
  scenario 10).
- **T339** Integration: authenticated page responses carry no-store cache headers (scenario 9,
  second clause).
- **T340** Re-run T310 and T311. Architecture tests green, Phase 1 and 2 suites still green
  unmodified.

## Manual demo verification

- **T341** Runbook section: anonymous browse → sign in → initials appear → create → publish
  succeeds → sign out → anonymous view returns. Screenshot each step for the fallback slide.
- **T342** Runbook section: sign in as the read-only account → list renders → publish refused with
  the permission message. Note alongside it that Phase 3a proved the same denial app-to-app with no
  API change between the two.
- **T343** Runbook pre-demo checklist: secret not expired, admin consent still granted, both accounts
  sign in, port 7002 free, redirect URI log line matches the registration.

## Polish

- **T344** [P] Update the root `README.md`: Phase 3b section, the note that a tenant is now required,
  the pre-Phase-3 tag for readers without one, and the token cache caveat.
- **T345** [P] XML doc comments on `UserAccessTokenHandler`, `ClaimsPrincipalExtensions`, and
  `ApiOptions`, each stating its layer and why it lives in `Web` rather than lower.
- **T346** [P] A short `docs/phase3b-diff-tour.md` walking the diff in demo order: registration,
  `Program.cs`, attributes, handler, partial. This is the artifact the audience actually looks at.
- **T347** `dotnet build` with warnings as errors, then every test suite. All green.

## Definition of done

- [ ] T300–T347 complete
- [ ] Constitution at v1.2.0 with the Article IX addendum committed
- [ ] Phase 1, 2, and 3a suites pass unmodified
- [ ] Architecture test T310 passes
- [ ] All twelve acceptance scenarios covered — ten automated, scenarios 6 and 11 manual per runbook
- [ ] No client secret, tenant id, or account credential in any committed file
- [ ] `git diff` against the Phase 3a tag reads as additive and confined to `Web` plus one additive
      change in `Client`
