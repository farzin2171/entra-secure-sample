# Contract: `ApiResultExtensions.ToActionResult` — the `Forbidden` path

**Feature**: `004-web-entra-auth` | **Source**: [spec.md](../spec.md) FR-317, research.md R4

This feature introduces no new HTTP endpoint and no new wire-format DTO — it consumes the existing
Event Programs API contract (`specs/003-api-entra-id/contracts/`) unchanged. The one internal contract
this feature adds is the shape every `EventProgramsController` write action must use to handle a `403`
from the API, so FR-317 ("clear message, same page, no lost input") is met the same way everywhere
instead of once per action.

## Signature (additive — existing overload keeps working unchanged)

```csharp
public static IActionResult ToActionResult(
    this ApiResult result,
    Controller controller,
    Func<IActionResult> onSuccess,
    Func<IActionResult>? onValidationFailure = null,
    Func<string, IActionResult>? onConflict = null,
    Func<IActionResult>? onNotFound = null,
    Func<IActionResult>? onForbidden = null);   // new
```

## Behavior

| `result` state | `onForbidden` supplied | Response |
|---|---|---|
| `IsForbidden` | Yes | `controller.Response.StatusCode = 403`; the supplied delegate runs — expected to redisplay the current view/page with a `TempData`/`ModelState` message stating the action is not permitted for the user's account, and with the form's entered values intact (FR-317) |
| `IsForbidden` | No | Unchanged existing behavior: `403` + the generic `AccessDenied` view |

Call sites that can produce a `403` from a user-initiated write (`Create`, `Edit`, `Publish`, `Cancel`,
`Delete` and their confirmed variants) supply `onForbidden`. `Index`/`Details`/`GetById`-style reads,
which spec User Story 1 keeps anonymous-reachable and which the API does not forbid for an authenticated
reader, need not.

## Message text

The message shown is a Web-layer concern, not carried in `ApiResult` (which, per its own doc comment, is
deliberately state-only — no response message or raw body). A fixed, action-agnostic string such as
*"Your account does not have permission to publish this program."* (substituting the verb per action)
satisfies FR-317 without needing the API's Problem Details `detail` text
(`specs/003-api-entra-id/contracts/error-responses.md`), which is itself generic
("The caller does not hold a required permission for this action.").

## Non-goals of this contract

- It does not change `ApiResult`, `ApiResult<T>`, or the API's response shape — those are already final
  from Phase 2/3a.
- It does not attempt to distinguish *which* of the four permissions was missing; the API's `403` carries
  no such detail today; a per-permission message would require an API change, which is out of scope
  (spec Non-Goals).
