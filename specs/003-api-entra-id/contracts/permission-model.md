# Contract: Endpoint → Permission Mapping

**Feature**: `003-api-entra-id` | **Source**: [spec.md](../spec.md) FR-003/FR-004, [data-model.md](../data-model.md)

The authoritative contract: which permission each endpoint requires, enforced by
`[RequiredScopeOrAppPermission]` on the controller action. Route is the real Phase 1 route
(`api/event-programs`, hyphenated) — see research.md R5 for why this differs from the source
walkthrough's `api/eventprograms`.

| Method | Route | Action | Required permission | Success (fully-permissioned) | Denied (missing permission) |
|---|---|---|---|---|---|
| GET | `/api/event-programs` | `List` | `EventPrograms.Read` | 200 | 403 |
| GET | `/api/event-programs/{id}` | `GetById` | `EventPrograms.Read` | 200 | 403 |
| POST | `/api/event-programs` | `Create` | `EventPrograms.Write` | 201 | 403 |
| PUT | `/api/event-programs/{id}` | `Update` | `EventPrograms.Write` | 204 | 403 |
| DELETE | `/api/event-programs/{id}` | `Delete` | `EventPrograms.Write` | 204 | 403 |
| POST | `/api/event-programs/{id}/publish` | `Publish` | `EventPrograms.Publish` | 204 | 403 |
| POST | `/api/event-programs/{id}/cancel` | `Cancel` | `EventPrograms.Cancel` | 204 | 403 |

Every row above returns **401** instead, regardless of the row, when no valid token is presented
(spec FR-001/FR-002, User Story 2) — the `[Authorize]` fallback policy runs before any
per-action attribute is evaluated.

Each permission is registered twice in Entra ID, under the same string value:

| Permission string | As an app role (this phase — app-only callers) | As a delegated scope (Phase 3b — reserved, inert this phase) |
|---|---|---|
| `EventPrograms.Read` | Allowed member type: Applications | Who can consent: Admins and users |
| `EventPrograms.Write` | Allowed member type: Applications | Who can consent: Admins and users |
| `EventPrograms.Publish` | Allowed member type: Applications | Who can consent: Admins and users |
| `EventPrograms.Cancel` | Allowed member type: Applications | Who can consent: Admins and users |

`AcceptedAppPermission` reads the app role from the token's `roles` claim; `AcceptedScope` reads
the delegated scope from `scp`. Both are declared on every attribute now so Phase 3b requires no
controller change — only a delegated sign-in flow added upstream of the same tokens.
