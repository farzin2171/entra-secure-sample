# Quickstart: Web Front-End Authentication

**Feature**: `004-web-entra-auth` | **Source**: [spec.md](./spec.md), [plan.md](./plan.md)

This feature requires a real Entra ID tenant (Constitution Article IX, amended for Phase 3 — see
[plan.md](./plan.md) Constitution Check). The steps below are split into what must be done by hand in
the Entra ID portal — this agent cannot do this part — and what to run once that's done.

## 1. One-time Entra ID setup (manual, outside the codebase)

Do this before running the app with real authentication. Record every id/secret/expiry in a local
runbook — never in a file that gets committed (FR-319).

1. **Register the web application** as a new app registration, separate from the Phase 3a Postman
   client:

   | Setting | Value |
   |---|---|
   | Name | `EntraSample.Events.Web` |
   | Platform | Web |
   | Redirect URI | `https://localhost:7002/signin-oidc` |
   | Front-channel logout URL | `https://localhost:7002/signout-oidc` |
   | Supported account types | Single tenant |
   | Credential | Client secret (record its expiry) |

2. **Grant delegated API permissions**: on the Web app registration, add the four
   `EventPrograms.Read/.Write/.Publish/.Cancel` delegated permissions exposed by the API app
   registration (Phase 3a), and grant admin consent so the demo doesn't stall on a consent prompt.

3. **Widen app role assignability** (research.md R1): on the **API** app registration, edit each of the
   four `EventPrograms.*` app roles so "Allowed member types" includes Users/Groups (not just
   Applications). This is what lets a signed-in human — not just a service principal — be assigned a
   subset of the four permissions.

4. **Assign the Web app's own service principal the `EventPrograms.Read` app role** (research.md
   addendum): the API now requires a token on every request, including the catalogue reads an
   anonymous visitor triggers. There is no signed-in user to acquire a delegated token for in that
   case, so the Web app acquires an app-only (client-credentials) token for its own service principal
   instead — which only succeeds once this role is assigned, exactly as any other service principal in
   Phase 3a. No API change; this is the same app-role mechanism, applied to one more caller.

5. **Add optional ID token claims**: `given_name`, `family_name` on the Web app registration, so
   `ClaimsPrincipalExtensions.Initials()` has its primary source (FR-011).

6. **Create two demo accounts** (or reuse two test users) and assign API app roles directly to them:
   - Full-access user: all four roles.
   - Read-only user: `EventPrograms.Read` only.

   Verify in [jwt.ms](https://jwt.ms) that each user's API access token's `roles` claim matches.

## 2. Configuration

```jsonc
// appsettings.json — non-secret values only
{
  "AzureAd": {
    "Instance": "https://login.microsoftonline.com/",
    "TenantId": "<tenant-id-from-step-1>",
    "ClientId": "<client-id-from-step-1>",
    "CallbackPath": "/signin-oidc",
    "SignedOutCallbackPath": "/signout-oidc"
  },
  "EventProgramsApi": {
    "BaseUrl": "https://localhost:7001",
    "Scopes": [ "api://<api-app-id>/EventPrograms.Read", "api://<api-app-id>/EventPrograms.Write", "api://<api-app-id>/EventPrograms.Publish", "api://<api-app-id>/EventPrograms.Cancel" ],
    "AppOnlyScope": "api://<api-app-id>/.default"
  }
}
```

```bash
dotnet user-secrets set "AzureAd:ClientSecret" "<the secret from step 1>" --project src/EntraSample.Events.Web
```

Missing or malformed values in either section fail the app at startup with a message naming the missing
key (FR-320) — this is verified by a unit test, not just by inspection. `AppOnlyScope` is the
client-credentials `.default` scope for step 4 above; `ApiTokenHandler` requests it only when there is
no signed-in user.

## 3. Run it

```bash
dotnet run --project src/EntraSample.Events.Api      # Phase 3a, unchanged
dotnet run --project src/EntraSample.Events.Web       # this feature
```

Browse `https://localhost:7002/` anonymously first — the programme list should render with a **Sign in**
control and no write controls (spec Acceptance Scenario 1). Then walk the primary story end to end:

1. Click a write action (e.g., **Create**) while signed out → redirected to Entra ID, not an error.
2. Sign in as the full-access demo user → land back on the Create page (not the home page).
3. The header shows initials, not "Guest".
4. Create and publish a program → success.
5. Sign out → anonymous view returns; pressing Back does not show the authenticated page again.
6. Sign in as the read-only demo user → programme list renders; attempting to publish shows the
   in-app "not permitted" message, on the same page, with any entered data intact.

## 4. Automated verification

```bash
dotnet build -warnaserror
dotnet test tests/EntraSample.Events.ArchitectureTests
dotnet test tests/EntraSample.Events.Web.UnitTests
dotnet test tests/EntraSample.Events.Web.UiTests   # full CRUD suite; regression gate
```

The architecture test suite must show the existing `WebLayerRules` rules green plus the new one
(FR-023: no `Microsoft.Identity.*` reference from `Services`/`Data`/`Domain`). None of the
`Web.UnitTests` authenticated-flow tests contact the real tenant — they use a test authentication scheme
and a stubbed token acquisition (research.md R5), so this whole step needs no Entra ID access.

`Web.UiTests` drives real `dotnet run` processes for both the API and the Web app (research.md R5) and,
since research R5 already ruled out scripting a real interactive Entra ID sign-in into that suite, both
processes run under `ASPNETCORE_ENVIRONMENT=UiTest` — a test-only environment name that activates a
matching pair of bypass authentication schemes (`UiTestAuthenticationHandler` in the Web app,
`UiTestBearerAuthenticationHandler` in the API), so every request in that suite is treated as one fixed,
fully-permissioned identity without a live tenant. This is never reached under `Development` or
`Production`; it exists solely so the suite's 15 create/edit/publish/cancel/delete scenarios — written
before this feature and unable to complete a real interactive sign-in — keep exercising real HTTP end to
end. See `src/EntraSample.Events.Web/Program.cs` and `src/EntraSample.Events.Api/Program.cs` for the
exact gate.
