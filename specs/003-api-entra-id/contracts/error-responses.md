# Contract: Authentication/Authorization Error Responses

**Feature**: `003-api-entra-id` | **Source**: [spec.md](../spec.md) FR-002, Constitution Article VII

New for this feature (research.md R4): 401 and 403 responses now carry a Problem Details body,
matching the shape `ProblemDetailsExceptionMiddleware` already uses for every other error, so the
API has exactly one error contract regardless of cause.

## 401 — no valid token

```json
{
  "type": "https://.../problems/unauthorized",
  "title": "Unauthorized",
  "status": 401,
  "detail": "A valid bearer token is required to call this endpoint."
}
```

Triggers: no `Authorization` header, malformed token, expired token, wrong issuer, wrong audience.
Response also carries the standard `WWW-Authenticate: Bearer error="..."` header
`Microsoft.Identity.Web` already sets — that header is preserved unchanged; only the body is new.

## 403 — authenticated, but missing the specific permission

```json
{
  "type": "https://.../problems/forbidden",
  "title": "Forbidden",
  "status": 403,
  "detail": "The caller does not hold a required permission for this action."
}
```

Triggers: valid token, but neither the required app role (`roles`) nor the required delegated
scope (`scp`) for the specific action is present — i.e., the exact case
`[RequiredScopeOrAppPermission]` guards on each controller action (see
[permission-model.md](permission-model.md)).

This is the same `type`/`title` shape `ForbiddenException` already produces (403, from
`ProblemDetailsExceptionMiddleware`) for the pre-existing, previously-unreachable service-layer
check — spec FR-002 requires 401 and 403 to be distinguishable from each other, not from one
another's cause, so both 403 sources intentionally share one shape.

## Distinguishing 401 from 403 (spec FR-002)

| | Caller identity | Response |
|---|---|---|
| No/invalid token | Unknown | 401, `.../unauthorized` |
| Valid token, missing permission for this action | Known (`azp`/`appid`/`oid`) | 403, `.../forbidden` |
| Valid token, permission present | Known | 200/201/204 per [permission-model.md](permission-model.md) |
