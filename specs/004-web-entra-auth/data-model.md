# Data Model: Web Front-End Authentication

**Feature**: `004-web-entra-auth` | **Date**: 2026-08-13 | **Source**: [spec.md](./spec.md), research.md
R1/R6, `specs/003-api-entra-id/data-model.md`

No entity is added, persisted, or changed by this feature (spec: Key Entities — "None"). What follows is
the *claims and configuration* shape this feature reads or introduces, and how it maps onto the existing
`IUserPermissions` seam — the Web-layer analogue of Phase 3a's `IEventProgramAuthorizationContext`
mapping.

## Value object: Signed-in user (per request)

Represented by the framework's `ClaimsPrincipal` (`HttpContext.User`) for the duration of a request.
Nothing new is introduced to hold it; `ClaimsPrincipalExtensions` (research R6) reads it in one place.

| Claim read | Present when | Used for |
|---|---|---|
| `given_name`, `family_name` | Optional ID token claims, configured on the Web app registration (`docs/phase3b-tasks.md` T303) | `ClaimsPrincipalExtensions.Initials()` primary path (FR-011) |
| `name` (display name) | Always, once signed in | `Initials()` fallback path (FR-012); `ClaimsPrincipalExtensions.AccountName()`'s display half (FR-013) |
| `preferred_username` | Always, once signed in | `AccountName()` (FR-013) |

## Value object: API access token claims (as consumed by `ClaimsUserPermissions`)

The access token `ApiTokenHandler` acquires and attaches as a bearer token (not the ID token — see
research R1). Signature, issuer, audience, and expiry are validated by `Microsoft.Identity.Web`/the API
before any claim here is trusted; this feature only reads `roles` from the already-acquired token to
decide what to show, never to enforce anything.

| Claim | Present when | Used for |
|---|---|---|
| `roles` | The signed-in user (or a group they belong to) is assigned one or more of the four `EventPrograms.*` app roles on the API app registration, widened to allow User/Group assignment (research R1) | `ClaimsUserPermissions.CanEdit`/`CanPublish`/`CanDelete` |

## Mapping: API access token `roles` → `IUserPermissions`

`IUserPermissions` (`src/EntraSample.Events.Web/Security/IUserPermissions.cs`) is unchanged — this
feature adds one new implementation, `ClaimsUserPermissions`, registered in `WebModule` in place of
`AllowAllUserPermissions`. Its formula deliberately mirrors the Services-layer mapping Phase 3a already
established for `IEventProgramAuthorizationContext`
(`specs/003-api-entra-id/data-model.md`, "Mapping: Token claims → IEventProgramAuthorizationContext"),
since the member names were chosen to match:

| Member | Computed as | Read by |
|---|---|---|
| `CanEdit` | `roles` contains `EventPrograms.Write` OR `EventPrograms.Cancel` | `EventProgramDetailsViewModel.CanEdit`; hides/shows the Edit action (FR-318) |
| `CanPublish` | `roles` contains `EventPrograms.Publish` | `EventProgramDetailsViewModel.CanPublish` **and** `CanCancel` (Phase 2 quirk — see research R7; not changed by this feature) |
| `CanDelete` | `roles` contains `EventPrograms.Write` | `EventProgramDetailsViewModel.CanDelete` |
| `DisplayName` | `ClaimsPrincipalExtensions` display-name resolution (this feature), same source `_UserNav` already expects (Phase 2 comment: "the name the navigation region shows for the current user") | `_UserNav.cshtml` tooltip / hover text (FR-013) |

This mapping is a **courtesy only** (FR-318): every action it gates is independently re-checked by the
API's own `[RequiredScopeOrAppPermission]` against the same `roles` claim. A mismatch here (e.g., the
Phase 2 `CanCancel`/`CanPublish` conflation in research R7) can at worst show or hide a control
incorrectly — it can never grant an action the API would refuse.

## Value object: Authentication configuration

Bound from `appsettings.json`/user secrets/environment at startup, validated with `ValidateOnStart` so a
missing key fails before the first request (FR-320).

| Section | Key(s) | Source | Notes |
|---|---|---|---|
| `AzureAd` | `Instance`, `TenantId`, `ClientId`, `CallbackPath`, `SignedOutCallbackPath` | `appsettings.json` | Non-secret; matches the registration table this feature's registration produces (`docs/phase3b-tasks.md` T301) |
| `AzureAd:ClientSecret` | — | `dotnet user-secrets` (dev) / environment variable (deployed) | Never in a committed file (FR-319) |
| `EventPrograms.Web:Scopes` (or similar) | Requested delegated scopes for the API | `appsettings.json` | The scopes `ApiTokenHandler` requests via `GetAccessTokenForUserAsync` |

`EventsApi:BaseUrl` (the API's address) already exists from Phase 2 and is unchanged.

## Relationships

```text
Signed-in user ──(OIDC sign-in)──▶ Session cookie + cached tokens (AddInMemoryTokenCaches)
Session ──(ApiTokenHandler.SendAsync)──▶ API access token (roles claim = assigned EventPrograms.* app roles)
API access token ──(read by ClaimsUserPermissions)──▶ IUserPermissions flags (courtesy only)
API access token ──(attached as bearer token)──▶ Event Programs API ──(re-checked by [RequiredScopeOrAppPermission])──▶ 200/403
ClaimsPrincipal ──(read by ClaimsPrincipalExtensions)──▶ Initials(), AccountName() ──▶ _UserNav.cshtml
```

## Request/response shape changes

None to the Event Programs API's contracts. The one Web-internal shape change is additive:
`ApiResultExtensions.ToActionResult` gains an optional `onForbidden` parameter
(see [contracts/forbidden-handling.md](contracts/forbidden-handling.md)); `ApiResult`/`ApiResult<T>`
themselves are unchanged, since `IsForbidden` and `IsUnavailable` already exist.
