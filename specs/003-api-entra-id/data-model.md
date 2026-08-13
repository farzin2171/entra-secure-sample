# Data Model: Secure Event Programs API with Microsoft Entra ID

**Feature**: `003-api-entra-id` | **Date**: 2026-08-11 | **Source**: [spec.md](spec.md) FR-001..FR-010

No persisted entity is added or changed by this feature — `EventProgram` and its repository are
exactly as Phase 1 left them (spec FR-010 / SC-005). What follows is the *authorization* data
model: the shapes that travel in a token and how they resolve to the existing
`IEventProgramAuthorizationContext` seam.

## Entity: Permission

One of four fixed values. Not a persisted entity — defined once, as identically-named strings, in
both an Entra ID app role (for app-only callers, this phase) and a delegated scope (for Phase 3b).

| Value | Grants | Spec source |
|---|---|---|
| `EventPrograms.Read` | `GET /api/event-programs`, `GET /api/event-programs/{id}` | FR-003 (View) |
| `EventPrograms.Write` | `POST /api/event-programs`, `PUT /api/event-programs/{id}`, `DELETE /api/event-programs/{id}` | FR-003 (Manage) |
| `EventPrograms.Publish` | `POST /api/event-programs/{id}/publish` | FR-003 (Publish) |
| `EventPrograms.Cancel` | `POST /api/event-programs/{id}/cancel` | FR-003 (Cancel) |

Each is independently grantable (FR-004): holding one implies nothing about the other three.
Granting and revoking happens entirely in the Entra ID portal (spec Clarification 1) — there is no
in-app representation of "which application holds which permission" beyond the token Entra ID
issues at request time.

## Entity: Calling Application (Service Client)

Represents an Entra ID app registration acting as a non-human caller (spec: Calling Application).
Not persisted by this API — its identity and grants live entirely in Entra ID; the API only ever
sees the token it presents.

| Attribute | Source | Notes |
|---|---|---|
| Application (client) ID | Entra ID app registration | Appears as `azp` (app-only) or `appid` (v1 token) in the token |
| Granted permissions | Entra ID application permissions, after admin consent | Appear as one or more `roles` claim values (app-only, this phase) — `scp` is reserved for Phase 3b delegated tokens |
| Admin consent state | Entra ID | Ungranted-but-not-consented permissions never appear in `roles` — from the API's point of view, "not consented" and "not granted" are indistinguishable (spec Edge Case, FR-009) |

## Value object: Token Claims (as consumed by this feature)

The subset of an incoming JWT's claims this feature reads. Everything else (signature, issuer,
audience, expiry) is validated by `Microsoft.Identity.Web` before a request ever reaches
application code.

| Claim | Present when | Used for |
|---|---|---|
| `roles` | App-only token, after admin consent | `[RequiredScopeOrAppPermission(AcceptedAppPermission = [...])]` on each controller action; also read directly by `EntraAuthorizationContext` |
| `scp` | Delegated token (Phase 3b only — never present on the app-only tokens this phase issues) | Same attribute's `AcceptedScope` side; inert until Phase 3b |
| `oid` | Delegated token (Phase 3b) | `CurrentUserId`, when present |
| `azp` | App-only token (v2) | `CurrentUserId`, when `oid` absent |
| `appid` | App-only token (v1) | `CurrentUserId`, when both `oid` and `azp` absent |

## Mapping: Token claims → `IEventProgramAuthorizationContext`

The interface itself is unchanged from Phase 1 (Constitution Article VIII — see research.md R3 for
why). `EntraAuthorizationContext` computes each member from the claims above:

| Member | Computed as | Read by |
|---|---|---|
| `CanEdit` | `roles`/`scp` contains `EventPrograms.Write` OR `EventPrograms.Cancel` | `EventProgramService.CreateAsync`, `UpdateAsync`, `CancelAsync` |
| `CanPublish` | `roles`/`scp` contains `EventPrograms.Publish` | `EventProgramService.PublishAsync` |
| `CanDelete` | `roles`/`scp` contains `EventPrograms.Write` | `EventProgramService.DeleteAsync` |
| `CurrentUserId` | `oid` ?? `azp` ?? `appid` | Not yet consumed anywhere (available for future audit use, per spec FR-007) |

## Relationships

```text
Calling Application ──(admin consent, in Entra ID)──▶ zero or more Permission grants
Calling Application ──(client credentials flow)──▶ Token (roles claim = granted, consented Permissions)
Token ──(read by EntraAuthorizationContext)──▶ IEventProgramAuthorizationContext flags
IEventProgramAuthorizationContext ──(consulted by, unchanged)──▶ EventProgramService
```

`EventProgram` has no relationship to any of the above — it is the resource being protected, not a
participant in the authorization model.

## Request/response shape changes

None. Every existing `Contracts` DTO (`CreateEventProgramRequest`, `EventProgramResponse`, etc.) is
unchanged. The only new response *shape* is the Problem Details body now returned for 401 and 403
(see [contracts/error-responses.md](contracts/error-responses.md)) — not a new DTO type, the
existing `ProblemDetails`/`ValidationProblemDetails` convention extended to two more status codes.
