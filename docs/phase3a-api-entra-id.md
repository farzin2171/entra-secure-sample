# Phase 3a — Secure the API with Microsoft Entra ID (Postman-testable)

**Scope of this step:** protect the Event Programs API only. No MVC front end, no browser sign-in.
The only client is Postman, acting as a **daemon/service client** (client credentials flow).

This keeps Phase 3a a small, additive diff and leaves delegated user sign-in (Phase 3b, needed by
the MVC front end) for later. The permission model below is designed so 3b slots in without rework.

---

## 1. Permission model

The Phase 1 API surface deliberately split status transitions into separate endpoints so each can
carry its own permission. Mirror that in Entra ID:

| Endpoint | App role (app-only) | Delegated scope (Phase 3b) |
|---|---|---|
| `GET /api/eventprograms`, `GET /{id}` | `EventPrograms.Read` | `EventPrograms.Read` |
| `POST`, `PUT`, `DELETE` | `EventPrograms.Write` | `EventPrograms.Write` |
| `POST /{id}/publish` | `EventPrograms.Publish` | `EventPrograms.Publish` |
| `POST /{id}/cancel` | `EventPrograms.Cancel` | `EventPrograms.Cancel` |

Register **both** the app role and the delegated scope for each name now. App roles land in the
token as `roles`; delegated scopes land as `scp`. `RequiredScopeOrAppPermission` accepts either,
so the controller attributes you write today keep working unchanged in Phase 3b.

---

## 2. Entra ID configuration

### 2.1 API app registration

Portal → **Entra ID → App registrations → New registration**

- Name: `EventPrograms.Api`
- Supported account types: *Accounts in this organizational directory only*
- Redirect URI: leave empty (an API has none)

Record **Application (client) ID** and **Directory (tenant) ID**.

**Expose an API:**
1. *Expose an API* → **Add** next to Application ID URI → accept `api://{api-client-id}`.
2. *Add a scope*, four times, one per row in the table above:
   - Scope name: e.g. `EventPrograms.Read`
   - Who can consent: **Admins and users**
   - Admin consent display name / description: fill in something readable — these strings show up
     on the consent screen, so they're worth doing properly for a demo.

**App roles** (*App roles* → **Create app role**), four times:
- Display name: `Read event programs`
- Allowed member types: **Applications**
- Value: `EventPrograms.Read`
- Description + Enable this app role ✔

> Keep scope value and app role value **identical strings**. That's what makes one attribute cover
> both flows.

### 2.2 Postman client app registration

- New registration, name `EventPrograms.PostmanClient`, no redirect URI (client credentials).
- *Certificates & secrets* → **New client secret** → copy the value immediately.
- *API permissions* → **Add a permission** → *My APIs* → `EventPrograms.Api` →
  **Application permissions** → tick all four roles → Add.
- **Grant admin consent** for the tenant. Application permissions do not work without it — this is
  the single most common reason a token comes back with no `roles` claim.

---

## 3. Code changes

Everything below lands in the **Api** project only. The Services, Data, and Domain layers are
untouched, so the NetArchTest suite stays green — worth calling out during the demo: the security
layer is genuinely additive.

### 3.1 Package

```bash
dotnet add src/EventPrograms.Api package Microsoft.Identity.Web
```

Let the CLI resolve the latest version rather than pinning; `Microsoft.Identity.Web` tracks the
target framework closely.

### 3.2 `appsettings.json`

```json
{
  "AzureAd": {
    "Instance": "https://login.microsoftonline.com/",
    "TenantId": "<tenant-id>",
    "ClientId": "<api-client-id>",
    "Audience": "api://<api-client-id>"
  }
}
```

No secret here — the API validates tokens, it never requests them.

### 3.3 `Program.cs`

```csharp
using Microsoft.Identity.Web;

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));

builder.Services.AddAuthorization(options =>
{
    // Every endpoint requires an authenticated caller unless it opts out.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
```

Then, in the pipeline — order matters:

```csharp
app.UseAuthentication();
app.UseAuthorization();
```

For the demo, one line makes token problems visible instead of silent:

```csharp
if (app.Environment.IsDevelopment())
{
    IdentityModelEventSource.ShowPII = true; // Microsoft.IdentityModel.Logging
}
```

Leave that guarded by `IsDevelopment()` — it puts token contents in logs.

### 3.4 Controller attributes

```csharp
[ApiController]
[Route("api/eventprograms")]
[Authorize]
public class EventProgramsController : ControllerBase
{
    [HttpGet]
    [RequiredScopeOrAppPermission(
        AcceptedScope = ["EventPrograms.Read"],
        AcceptedAppPermission = ["EventPrograms.Read"])]
    public Task<ActionResult<IEnumerable<EventProgramResponse>>> List() => ...;

    [HttpPost]
    [RequiredScopeOrAppPermission(
        AcceptedScope = ["EventPrograms.Write"],
        AcceptedAppPermission = ["EventPrograms.Write"])]
    public Task<ActionResult<EventProgramResponse>> Create(...) => ...;

    [HttpPost("{id:guid}/publish")]
    [RequiredScopeOrAppPermission(
        AcceptedScope = ["EventPrograms.Publish"],
        AcceptedAppPermission = ["EventPrograms.Publish"])]
    public Task<IActionResult> Publish(Guid id) => ...;

    // cancel → EventPrograms.Cancel, put/delete → EventPrograms.Write
}
```

A failing scope check returns **403** with a Problem Details body, which matches the RFC 7807
convention already in place. A missing or invalid token returns **401**.

### 3.5 Activate the Phase 1 seam

`IEventProgramAuthorizationContext` was introduced in Phase 1 with a permissive
`AllowAllAuthorizationContext`. This is where it earns its keep.

```csharp
// src/EventPrograms.Api/Security/EntraAuthorizationContext.cs
internal sealed class EntraAuthorizationContext(IHttpContextAccessor accessor)
    : IEventProgramAuthorizationContext
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public string? ActorId =>
        User?.FindFirst("oid")?.Value                    // user object id (Phase 3b)
        ?? User?.FindFirst("azp")?.Value                 // calling app id (app-only)
        ?? User?.FindFirst("appid")?.Value;              // v1 token equivalent

    public string? ActorName =>
        User?.FindFirst("name")?.Value ?? "service-principal";
}
```

Registration — replace the permissive default:

```csharp
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IEventProgramAuthorizationContext, EntraAuthorizationContext>();
```

The implementation lives in the Api layer because it depends on `IHttpContextAccessor`; the
interface stays where Phase 1 put it. Services keep depending only on the abstraction.

**Keep `AllowAllAuthorizationContext`** — the integration test suite needs it.

### 3.6 Scalar / OpenAPI

So the Scalar UI can send a bearer token:

```csharp
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Components ??= new();
        document.Components.SecuritySchemes["bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT"
        };
        return Task.CompletedTask;
    });
});
```

### 3.7 Keep integration tests green

`WebApplicationFactory` tests will start returning 401 the moment `FallbackPolicy` lands. Swap in a
test handler rather than weakening the production config:

```csharp
builder.ConfigureTestServices(services =>
{
    services.AddAuthentication("Test")
        .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });

    services.PostConfigure<AuthorizationOptions>(o =>
        o.DefaultPolicy = new AuthorizationPolicyBuilder("Test")
            .RequireAuthenticatedUser().Build());

    services.AddScoped<IEventProgramAuthorizationContext, AllowAllAuthorizationContext>();
});
```

`TestAuthHandler` issues a principal carrying all four values in a `roles` claim. Then add two or
three *negative* tests — anonymous → 401, wrong-role principal → 403. Those are the tests that
actually demonstrate Phase 3 works.

---

## 4. Testing from Postman

### 4.1 Get a token

**New request → Authorization tab → Type: OAuth 2.0 → Configure New Token**

| Field | Value |
|---|---|
| Grant Type | Client Credentials |
| Access Token URL | `https://login.microsoftonline.com/{tenant-id}/oauth2/v2.0/token` |
| Client ID | Postman client's application ID |
| Client Secret | the secret value |
| Scope | `api://{api-client-id}/.default` |
| Client Authentication | Send as Basic Auth header |

**Get New Access Token → Use Token.**

The `/.default` suffix is not optional in client credentials. It means "every application
permission already consented for this client." Naming individual scopes here fails —
`AADSTS1002012` or similar.

### 4.2 Inspect the token before blaming the API

Paste the token into `jwt.ms` and confirm:

- `aud` = `api://{api-client-id}` (or the bare client id — configure `Audience` to match what you
  actually see)
- `roles` = the four values
- **no** `scp` claim (correct for app-only)
- `iss` = `https://login.microsoftonline.com/{tenant-id}/v2.0`

If `roles` is absent, admin consent wasn't granted. Nothing on the API side will fix that.

### 4.3 Calls to run

```
GET    {{baseUrl}}/api/eventprograms              → 200
POST   {{baseUrl}}/api/eventprograms              → 201
POST   {{baseUrl}}/api/eventprograms/{{id}}/publish → 204
GET    {{baseUrl}}/api/eventprograms  (no auth)   → 401
```

Save the token at collection level so every request inherits it, and keep one deliberately
unauthenticated request in the collection — during a live demo, showing the 401 is the point.

### 4.4 Demonstrating 403

Create a second client app registration granted only `EventPrograms.Read`, then call `/publish`
with its token. A 403 while a 200 comes back from `GET` is the clearest possible proof that
per-endpoint permissions are real and not decorative. This is the demo's payoff — worth the five
minutes of setup.

---

## 5. Troubleshooting

| Symptom | Cause |
|---|---|
| 401, `WWW-Authenticate: Bearer error="invalid_token"` | `aud` mismatch — compare `Audience` config against the token's actual `aud` |
| 401 with a v1 token (`iss` has no `/v2.0`) | Wrong token endpoint; use `/oauth2/v2.0/token` |
| 403 on every endpoint | `roles` claim missing → admin consent not granted |
| `AADSTS7000215` | Copied the secret **ID** instead of the secret **value** |
| `AADSTS500011` | App ID URI typo in the scope, or resource not found in tenant |
| Everything 401 including endpoints you meant to be open | `FallbackPolicy` applies everywhere; add `[AllowAnonymous]` to health checks |

---

## 6. Definition of done

- [ ] Two app registrations exist; admin consent granted
- [ ] Anonymous request → 401
- [ ] Fully-permissioned token → 200/201/204 across all seven endpoints
- [ ] Read-only token → 403 on publish, 200 on list
- [ ] `EntraAuthorizationContext` resolves the calling app id
- [ ] NetArchTest suite green — no new cross-layer references
- [ ] Integration tests green, including the new 401/403 cases
- [ ] Secrets in user-secrets or environment variables, not committed

---

## 7. What Phase 3b adds

- MVC front end, OIDC sign-in via `AddMicrosoftIdentityWebAppAuthentication`
- Downstream API token acquisition on behalf of the signed-in user
- Delegated scopes (`scp`) arriving in tokens — the controller attributes already accept them
- `EntraAuthorizationContext.ActorId` starts resolving `oid` instead of `azp`, with no code change

Controller attributes and the Services layer do not change. That's the design paying off.
