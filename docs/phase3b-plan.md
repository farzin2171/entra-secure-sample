# Implementation Plan: Web Front-End Authentication

**Feature Branch**: `feature/004-web-entra-auth`
**Spec**: `phase3b-spec.md`
**Constitution**: v1.2.0 (see amendment note below)

## Constitution check

| Article | Status | Note |
|---|---|---|
| I — Layer boundaries | Pass | All new code in `EntraSample.Events.Web`. |
| II — DbContext confinement | Pass | Not touched. |
| III — Repository/service chain | Pass | Not touched. |
| VIII — Security is a phase | Pass | This is that phase, second half. |
| IX — Demonstrability | **Conditional** | Phase 3b cannot run with zero external dependencies — it needs a tenant. See addendum. |
| X — Commits and branches | Pass | |

### Addendum required — Article IX

Article IX states the sample runs with `dotnet run` and no external dependencies. That held through
Phase 2 and was already qualified by Phase 3a. Amend Article IX to read:

> Phases 1 and 2 run with `dotnet run` and no external dependencies. Phase 3 requires an Entra ID
> tenant and is documented as such. Every phase boundary is a commit that runs green on its own
> terms, and the pre-Phase-3 tag remains runnable by a reader without a tenant.

Bump the constitution to **v1.2.0** and log the amendment before running `/speckit.plan`, or the
planner will correctly flag this phase as a violation.

## Technical context

**Language / runtime**: C# 14, .NET 10
**New packages** (web project only):

| Package | Purpose |
|---|---|
| `Microsoft.Identity.Web` | OIDC wiring, token acquisition, token cache |
| `Microsoft.Identity.Web.UI` | Sign-in and sign-out endpoints, so no account controller is written |

**Unchanged**: Api, Services, Data, Domain, Contracts, Client projects. The `Client` project's typed
client is extended by adding a message handler in `Web`, not by editing `Client`.

## Entra ID configuration

Two registrations already exist from Phase 3a: the API, and a Postman client. This phase adds a
third — the web application. It is a confidential client and must not reuse the Postman
registration.

| Setting | Value |
|---|---|
| Name | `EntraSample.Events.Web` |
| Platform | Web |
| Redirect URI | `https://localhost:7002/signin-oidc` |
| Front-channel logout URL | `https://localhost:7002/signout-oidc` |
| Supported account types | Single tenant |
| Credential | Client secret, expiry recorded in the demo runbook |
| API permissions | Delegated: `EventPrograms.Read`, `EventPrograms.Write`, `EventPrograms.Publish` on the API registration |
| Admin consent | Granted, so the demo does not stall on a consent prompt |
| Optional ID token claims | `given_name`, `family_name`, `email` |

The optional claims exist specifically to serve FR-311. They are also worth showing in `jwt.ms`
during the demo, alongside the Phase 3a app-permission token, to make the delegated/application
distinction concrete.

### Two demo users

Phase 3a demonstrated denial with a second Postman client. The delegated equivalent needs two
accounts, or one account and two groups. The simpler arrangement: create an Entra ID security group
`EventPrograms.Readers`, assign the read-only user to it, and use app-role or group-based scope
assignment such that the read-only user's token lacks `EventPrograms.Publish`. Record both accounts'
credentials in the runbook, not in the repository.

## Design decisions

### D1 — Selective authorization, not a global fallback policy

A fallback `RequireAuthenticatedUser` policy would gate every page and is one line shorter. It is
rejected because it destroys the demo: the audience never sees the anonymous state, so the sign-in
transition has no before. `[Authorize]` goes on the write actions of `EventProgramsController`;
`Index` and `Details` carry `[AllowAnonymous]` explicitly rather than by omission, so the intent is
readable.

### D2 — Token attachment via `DelegatingHandler`

The alternative is injecting `ITokenAcquisition` into the typed client and setting the header per
call. Rejected: it puts an authentication concern into the `Client` project, which Phase 2
deliberately kept free of it, and it relies on every future method remembering to do it. A
`DelegatingHandler` registered on the `HttpClient` in `Web` makes it structurally impossible to
issue an unauthenticated call, satisfying FR-308 by construction rather than by discipline.

### D3 — `[AuthorizeForScopes]` on the controller

Without it, a missing-consent condition throws `MicrosoftIdentityWebChallengeUserException` from
inside the handler and surfaces as a 500. With it, the framework converts that into a challenge.
This is the single most commonly omitted piece of this integration and is worth calling out on
stage.

### D4 — Initials computed in one extension method

`ClaimsPrincipalExtensions.Initials()` in the web layer, with the fallback ladder
given+family → display name → first character → `?`. Views call it and nothing else. This keeps
FR-315 testable as a pure function, which matters because FR-312's edge cases are tedious to
exercise through a browser.

### D5 — In-memory token cache, explicitly labelled

`AddInMemoryTokenCaches()` for the sample. A comment and a README line state that it does not
survive restart and does not work across instances, and name `AddDistributedTokenCaches` as the
production swap. Teaching code that hides a production caveat teaches the caveat away.

### D6 — 403 handling in the client result type

Phase 2's typed client already returns an `ApiResult` discriminating success from failure modes. Add
a `Forbidden` outcome rather than letting 403 fall into the generic failure bucket, so FR-317 can
produce a specific message and the controller can distinguish "you may not" from "it broke".

## Project structure

```
src/EntraSample.Events.Web/
├── Program.cs                                  (modified)
├── Authentication/
│   ├── UserAccessTokenHandler.cs               (new)
│   ├── ClaimsPrincipalExtensions.cs            (new)
│   └── ApiOptions.cs                           (new — bound and validated)
├── Controllers/
│   ├── EventProgramsController.cs              (modified — attributes only)
│   └── HomeController.cs                       (unchanged)
├── Views/Shared/
│   ├── _Layout.cshtml                          (modified — renders the partial)
│   └── _LoginPartial.cshtml                    (new)
└── wwwroot/css/site.css                        (modified — avatar styling)

src/EntraSample.Events.Client/
└── ApiResult.cs                                (modified — Forbidden outcome)

tests/EntraSample.Events.Web.Tests/
├── ClaimsPrincipalExtensionsTests.cs           (new)
├── AuthenticationFlowTests.cs                  (new)
└── TestAuthenticationHandler.cs                (new)
```

## Testing strategy

Real tokens never appear in tests. `WebApplicationFactory` replaces the cookie/OIDC scheme with a
test handler that mints a `ClaimsPrincipal` from a per-test descriptor, and replaces
`ITokenAcquisition` with a stub returning a fixed string. This lets the whole matrix — anonymous,
signed-in with publish, signed-in without publish, expired session — be exercised in-process.

| Scenario | Level |
|---|---|
| Initials derivation, all fallback branches | Unit, pure function |
| Challenge on protected page, return URL preserved | Integration, `WebApplicationFactory` |
| Anonymous page renders with sign-in control | Integration |
| Header renders initials for a signed-in principal | Integration, HTML assertion |
| Bearer token attached to every outbound call | Integration, stub handler asserts header presence |
| 403 produces the permission message, keeps form data | Integration |
| Layer isolation of `Microsoft.Identity.*` | Architecture, NetArchTest |
| End-to-end real sign-in | Manual, scripted in the runbook |

The last row is deliberate. A Playwright test against a live tenant is possible and is not worth the
fragility in a teaching sample; the runbook script covers it and the demo *is* the test.

## Risks

| Risk | Mitigation |
|---|---|
| `AADSTS50011` redirect mismatch mid-demo | Pin the HTTPS port in `launchSettings.json`; add a startup log line printing the effective redirect URI |
| Client secret expires between rehearsal and demo | Record the expiry in the runbook; check it as a pre-demo step |
| Consent prompt appears unexpectedly | Grant admin consent at registration time; keep `[AuthorizeForScopes]` in place as the safety net |
| Read-only user still gets publish because group claims are absent from the token | Verify in `jwt.ms` during rehearsal, not during the demo |
| Phase 2 tests break on the `ApiResult` change | Change is additive; run the Phase 2 suite unmodified as T3xx's first gate |
