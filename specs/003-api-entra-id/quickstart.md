# Quickstart: Secure Event Programs API with Microsoft Entra ID

**Feature**: `003-api-entra-id` — Phase 3a. Unlike Phase 1/2, the *demo* path needs a real
Microsoft Entra ID tenant and Postman; `dotnet test` itself stays zero-dependency (Constitution
Article IX) via the `Test` authentication scheme.

## Prerequisites

- .NET 10 SDK
- A Microsoft Entra ID tenant where you can register applications and grant admin consent
- Postman (or any OAuth2-capable HTTP client) — this phase is Postman-testable by design; there is
  no browser sign-in yet

## 1. Register the API and its callers in Entra ID

Full portal reference: `docs/phase3a-api-entra-id.md` §2. Three app registrations total — the
API once, plus one Postman client per demo you want to run.

### 1.1 The API itself — `EventPrograms.Api`

**Entra ID → App registrations → New registration**

- Name: `EventPrograms.Api`
- Supported account types: *Accounts in this organizational directory only*
- Redirect URI: leave empty — an API has none
- **Register**

On the **Overview** page, record the **Application (client) ID** and **Directory (tenant) ID** —
these become `ClientId` and `TenantId` in §2 below.

**Expose an API** (left nav):
1. Next to *Application ID URI* → **Add** → accept the default `api://<client-id>` → **Save**.
2. **Add a scope**, four times — one row per permission in
   [contracts/permission-model.md](contracts/permission-model.md):
   - Scope name: `EventPrograms.Read` (then `.Write`, `.Publish`, `.Cancel`)
   - Who can consent: **Admins and users**
   - Admin consent display name / description: anything readable — these strings appear on the
     consent screen

**App roles** (left nav) → **Create app role**, four times — same four values:
   - Display name: anything readable, e.g. `Read event programs`
   - Allowed member types: **Applications**
   - Value: `EventPrograms.Read` (then `.Write`, `.Publish`, `.Cancel`) — must exactly match the
     scope name above; that identical string is what lets one
     `[RequiredScopeOrAppPermission]` attribute accept either an app-only or a delegated caller
   - Description, and tick **Enable this app role** → **Apply**

### 1.2 The Postman client that calls it — `EventPrograms.PostmanClient`

This is the app registration Postman itself authenticates *as* — it has no UI, no user, no
redirect URI; it's a robot identity Postman uses to get a token via client credentials.

**Entra ID → App registrations → New registration**

- Name: `EventPrograms.PostmanClient`
- Supported account types: *Accounts in this organizational directory only*
- Redirect URI: leave empty — client credentials has no redirect step
- **Register**

Record its **Application (client) ID** too (this is the `Client ID` you'll put in Postman's
OAuth2 tab in §3 — different from `EventPrograms.Api`'s client ID).

**Certificates & secrets** (left nav) → **New client secret**:
- Description: anything, e.g. `postman-demo`
- Expires: your choice (90 days is fine for a demo)
- **Add**, then **copy the Value column immediately** — it is shown once and never again. (If
  you copy the Secret ID instead of the Value, Postman's token request fails with
  `AADSTS7000215` — see the Troubleshooting table in `docs/phase3a-api-entra-id.md` §5.)

**API permissions** (left nav) → **Add a permission** → **My APIs** → `EventPrograms.Api` →
**Application permissions** → tick all four (`Read`, `Write`, `Publish`, `Cancel`) → **Add
permissions**.

Back on the **API permissions** page, click **Grant admin consent for `<your tenant>`** →
**Yes**. This step is mandatory and easy to miss — an ungranted permission produces a token with
no `roles` claim at all, which looks identical to "not authenticated" from the API's point of
view (spec Clarification 1, Edge Case). Confirm the **Status** column now shows a green check
next to all four permissions.

### 1.3 A read-only Postman client, for the 403 demo — `EventPrograms.PostmanClient.ReadOnly`

Repeat §1.2 exactly, with two differences: name it `EventPrograms.PostmanClient.ReadOnly`, and
in **API permissions** grant only `EventPrograms.Read` (still needs its own client secret and
its own admin consent). This is what §5 below uses to show a 403 next to a 200.

## 2. Configure and run the API

```json
// src/EntraSample.Events.Api/appsettings.json — no secret; the API validates tokens, never requests them
{
  "AzureAd": {
    "Instance": "https://login.microsoftonline.com/",
    "TenantId": "<tenant-id>",
    "ClientId": "<api-client-id>",
    "Audience": "api://<api-client-id>"
  }
}
```

| `AzureAd` field | What it is | Where to find it in the Entra ID portal |
|---|---|---|
| `Instance` | The Entra ID cloud instance's base URL. Almost always `https://login.microsoftonline.com/` unless you're on a sovereign cloud (e.g. Azure Government, China). | Not tenant-specific — this default is correct for the vast majority of tenants. |
| `TenantId` | The directory (tenant) ID that owns every app registration in step 1. | **Entra ID → Overview** → "Tenant ID", or on `EventPrograms.Api`'s **Overview** page → "Directory (tenant) ID". |
| `ClientId` | `EventPrograms.Api`'s own application (client) ID — this is the *API's* identity, not either Postman client's. | `EventPrograms.Api`'s **Overview** page → "Application (client) ID". |
| `Audience` | The identifier URI you set when you exposed the API in step 1 — always `api://` followed by `EventPrograms.Api`'s client ID (the same GUID as `ClientId` above). | `EventPrograms.Api` → **Expose an API** → "Application ID URI". |

`TenantId`/`ClientId`/`Audience` are not secrets — `Microsoft.Identity.Web` uses them only to
*validate* incoming tokens, never to request one — but this project's own rule (plan.md,
Constitution Article VIII) still keeps real values out of `appsettings.json`, which stays
committed with placeholder zeros. Set your real values as user secrets instead, scoped to the
Api project only:

```powershell
dotnet user-secrets init --project src/EntraSample.Events.Api
dotnet user-secrets set "AzureAd:TenantId" "<your-tenant-id>" --project src/EntraSample.Events.Api
dotnet user-secrets set "AzureAd:ClientId" "<your-api-client-id>" --project src/EntraSample.Events.Api
dotnet user-secrets set "AzureAd:Audience" "api://<your-api-client-id>" --project src/EntraSample.Events.Api
```

User secrets override `appsettings.json` automatically in the `Development` environment and
live outside the repo (`%APPDATA%\Microsoft\UserSecrets\` on Windows) — nothing to `.gitignore`,
nothing to accidentally commit.

```powershell
dotnet run --project src/EntraSample.Events.Api
```

Every route now requires a token — including the seeded catalogue browsed without one in
Phase 1/2 (spec User Story 2).

## 3. Get a token in Postman

### 3.1 Set up the collection

1. **New Collection** (or open an existing one) → name it, e.g. `EventPrograms Phase 3a`.
2. Collection → **Variables** tab → add `baseUrl` = `https://localhost:7001` (match whatever port
   §2's `dotnet run` printed).
3. Collection → **Authorization** tab (not an individual request's — the collection's own) → set
   this up once here, in step 3.2, and every request in the collection inherits it automatically.

Doing this at the collection level, not per-request, is what makes §4/§5 below only take one
token setup instead of one per call.

### 3.2 Configure the OAuth 2.0 token

On the collection's **Authorization** tab:

| Field | Value |
|---|---|
| Type | **OAuth 2.0** |
| Add auth data to | Request Headers |
| Header Prefix | `Bearer` |

Scroll down to **Configure New Token** and fill in:

| Field | Value |
|---|---|
| Token Name | `EventPrograms fully-permissioned` (anything memorable) |
| Grant Type | **Client Credentials** |
| Access Token URL | `https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/token` |
| Client ID | `EventPrograms.PostmanClient`'s **Application (client) ID** (from §1.2) |
| Client Secret | the secret **Value** you copied in §1.2 (never the secret **ID**) |
| Scope | `api://<api-client-id>/.default` — `<api-client-id>` is `EventPrograms.Api`'s client ID from §1.1 |
| Client Authentication | **Send as Basic Auth header** |

Click **Get New Access Token**. Postman shows the raw token and claims — click **Use Token**;
Postman now attaches it to every request in the collection as an `Authorization: Bearer <token>`
header.

The `/.default` suffix is required for client credentials — naming individual scopes here (e.g.
`api://<api-client-id>/EventPrograms.Read`) fails with `AADSTS1002012` or similar; `/.default`
means "every application permission already consented for this client" (§1.2's admin consent
step is what populates that set).

### 3.3 Verify the token before blaming the API

Paste the token (the long string, not the whole response) into <https://jwt.ms> and confirm:

- `aud` matches the `Audience` value you set in §2 (either exactly `api://<api-client-id>`, or
  the bare `<api-client-id>` — if you see the bare form, set `Audience` to match it)
- `roles` lists all four permission values
- **no** `scp` claim — correct for an app-only token; `scp` only appears once Phase 3b adds
  delegated sign-in
- `iss` ends in `/v2.0` — a `/v1.0`-style issuer means the wrong token endpoint was used

If `roles` is empty, admin consent (§1.2's last step) wasn't granted — nothing on the API side
will fix that; go back and grant it, then request a new token (an already-issued token doesn't
retroactively gain the claim).

## 4. Calls to run (fully-permissioned token)

With the collection-level token from §3 in place, create these four requests in the collection
(each inherits the Authorization header automatically — nothing to configure per-request):

```text
GET    {{baseUrl}}/api/event-programs                       → 200
POST   {{baseUrl}}/api/event-programs                        → 201
POST   {{baseUrl}}/api/event-programs/{{id}}/publish          → 204
GET    {{baseUrl}}/api/event-programs         (no auth)      → 401
```

For the `POST` body (`Body` tab → **raw** → **JSON**):

```json
{
  "title": "Phase 3a Demo",
  "description": "Created from Postman with a fully-permissioned token.",
  "location": "Main Hall",
  "capacity": 50,
  "startsAt": "2027-01-15T09:00:00Z",
  "endsAt": "2027-01-15T17:00:00Z"
}
```

The `201` response body's `id` field is what `{{id}}` refers to in the `/publish` call above —
either paste it in manually, or add a **Tests** script on the `POST` request
(`pm.collectionVariables.set("id", pm.response.json().id);`) so it flows automatically into the
next request.

For the last row — the deliberately unauthenticated 401 — duplicate the `GET` request, then on
that copy's own **Authorization** tab set **Type** to **No Auth** (this overrides the
collection-level token just for this one request). Note the route is `event-programs`
(hyphenated) — the actual Phase 1 route, not the `eventprograms` form in the original walkthrough
doc. Keeping this request in the collection and showing its 401 next to the others' success is
the point (spec User Story 2, SC-001).

## 5. Demonstrate 403 (spec User Story 3, SC-004)

Get a second token using `EventPrograms.PostmanClient.ReadOnly`'s credentials (same steps as §3).
With that token:

```text
GET    {{baseUrl}}/api/event-programs                        → 200  (Read is granted)
POST   {{baseUrl}}/api/event-programs/{{id}}/publish          → 403  (Publish is not)
```

A 403 next to a 200 for the same resource, from two different tokens, is the whole point of the
per-endpoint permission model — five minutes of setup for the clearest possible proof enforcement
is real (spec SC-004).

## Test

```powershell
dotnet test
```

| Project | Verifies |
|---|---|
| `EntraSample.Events.UnitTests` | Unchanged — no service-layer logic changed by this feature |
| `EntraSample.Events.IntegrationTests` | Every Phase 1 scenario stays green under the `Test` auth scheme, plus new `AuthorizationTests`: anonymous → 401, wrong-permission → 403, per-permission → success (spec User Stories 1–3) |
| `EntraSample.Events.ArchitectureTests` | Unchanged — no new cross-layer references (Article VI) |

No Entra ID tenant is needed for `dotnet test` — `TestAuthHandler` issues principals with
configurable `role` claims entirely in-process.

## Phase gate

Phase 3a is complete when `dotnet test` passes all three projects, and — with a real tenant —
every call in §4/§5 above returns the status shown.

## What is deliberately still absent

- **Human sign-in / delegated tokens** — Phase 3b. The `scp`-accepting half of every
  `[RequiredScopeOrAppPermission]` attribute is already in place and inert.
- **Any in-app permission-management UI** — grants live entirely in the Entra ID portal
  (spec Clarification 1).
- **Real-time permission revocation** — a revoked permission takes effect on the caller's next
  token acquisition, not mid-token (spec Clarification 2).
