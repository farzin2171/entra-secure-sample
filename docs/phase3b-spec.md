# Feature Specification: Web Front-End Authentication

**Feature Branch**: `feature/004-web-entra-auth`
**Status**: Draft
**Phase**: 3b of 3
**Depends on**: 001 (Events API), 002 (Web front end), 003 (API secured with Entra ID)

## Summary

The web application from Phase 2 currently calls the API anonymously, which no longer works —
Phase 3a closed the API to unauthenticated callers. This phase gives the web application a signed-in
human. A visitor browses the programme anonymously, signs in with their organizational account when
they want to change something, sees their own initials in the header once signed in, and can sign
out again.

Underneath, the web application exchanges the signed-in user's session for an access token scoped to
the API and attaches it to every outbound call. Phase 3a's authorization rules then apply to a
*person* rather than a *service principal*, with no change to the API.

## Non-goals

- No user or role management inside the application. Group and role assignment happens in Entra ID.
- No local account store, no password handling, no registration flow.
- No B2C, no external identity providers, no multi-tenant sign-in. Single tenant, work accounts.
- No profile photo retrieval from Microsoft Graph. Initials are derived from token claims.
- No change to the API project. If this phase requires an API change, the change belongs in 003 and
  the conflict is surfaced rather than absorbed.

## User Scenarios

### Primary story

A coordinator opens the events site without signing in and browses the published programme, because
she often shares that link with colleagues who only need to read it. When she needs to add a
workshop, she clicks **Sign in**, authenticates with her work account, and lands back on the page she
was heading for. Her initials now sit in the top-right corner. She creates the workshop, publishes
it, and signs out at the end of the day; reopening the site shows the anonymous view again.

Later, a colleague with read-only access signs in and finds that the programme list renders normally
but publishing is refused.

### Acceptance scenarios

1. **Anonymous browse.** An unauthenticated visitor requests the programme list and receives it,
   rendered read-only, with a **Sign in** control in the header and no create, edit, publish, cancel,
   or delete controls.
2. **Challenge on protected page.** An unauthenticated visitor requests the create page and is
   redirected to Entra ID rather than shown an error.
3. **Return to intended page.** After authenticating, the visitor arrives at the create page they
   originally requested, not at the home page.
4. **Initials from name claims.** A signed-in user whose token carries given and family name claims
   sees exactly two uppercase initials in the header.
5. **Initials fallback.** A signed-in user whose token carries only a display name still sees
   initials; a user with a single-word name sees one initial. In no case is the control blank.
6. **Identity on hover.** The header control exposes the user's display name and account name, so a
   demo audience can see *which* account is signed in.
7. **Authenticated write.** A signed-in user with the publish scope publishes a program and the API
   returns success.
8. **Delegated denial.** A signed-in user without the publish scope reads the programme
   successfully, and publishing is refused with a clear in-app message rather than an unhandled
   exception or a blank page.
9. **Sign out.** A signed-in user signs out, is signed out at Entra ID as well as locally, returns
   to the anonymous view, and pressing Back does not restore an authenticated page from cache.
10. **Session expiry.** When the session cookie has expired, the next request to a protected page
    re-challenges rather than failing at the point of calling the API.
11. **Incremental consent.** If a required API scope has not been consented, the user is
    re-challenged for consent rather than shown a 500.
12. **No secrets in the tree.** The repository contains no client secret. The application fails at
    startup with a clear message if configuration is missing.

## Functional Requirements

### Authentication

- **FR-301** The web application authenticates users against a single Entra ID tenant using OpenID
  Connect authorization code flow with PKCE.
- **FR-302** Sign-in and sign-out endpoints are provided by `Microsoft.Identity.Web.UI` rather than a
  hand-written account controller.
- **FR-303** Sign-out terminates both the local authentication cookie and the Entra ID session via
  the front-channel logout endpoint.
- **FR-304** Authentication is applied selectively: the programme list and details pages allow
  anonymous access; every page that creates, edits, publishes, cancels, or deletes requires
  authentication.
- **FR-305** A challenge preserves the originally requested URL and returns the user there after
  sign-in.
- **FR-306** Responses on authenticated pages are marked non-cacheable so that Back does not display
  a previous user's view.

### Token acquisition

- **FR-307** The application acquires an access token for the API on behalf of the signed-in user,
  requesting the delegated scopes exposed by the API in Phase 3a.
- **FR-308** Every outbound call made by the typed API client carries that token as a bearer token.
  No call path exists that reaches the API without one.
- **FR-309** Token acquisition failure caused by missing consent results in a re-challenge, not an
  error page.
- **FR-310** Tokens are cached per user session. The cache implementation is configurable, and the
  in-memory default is documented as unsuitable for production.

### Identity display

- **FR-311** The header displays a circular control containing the signed-in user's initials,
  derived from the given and family name claims where present.
- **FR-312** Where those claims are absent, initials are derived from the display name; where that
  yields a single token, a single initial is shown. The control is never empty.
- **FR-313** The control exposes the user's display name and account name on hover and in an opened
  menu, and offers **Sign out**.
- **FR-314** When no user is signed in, the same header position shows a **Sign in** control.
- **FR-315** Claim reading happens in one named place in the web layer. Views do not index into the
  claims collection directly.

### Authorization surfacing

- **FR-316** A 401 from the API on an authenticated request causes a re-challenge.
- **FR-317** A 403 from the API is surfaced to the user as a message stating the action is not
  permitted for their account, on the page they were on, without losing entered data.
- **FR-318** Controls for actions the signed-in user cannot perform are hidden where the token makes
  that determinable, but a hidden control is treated as a courtesy and never as the enforcement
  point.

### Configuration and secrets

- **FR-319** Tenant id, client id, redirect paths, API base address, and API scopes live in
  `appsettings.json`. The client secret lives only in user secrets or environment variables.
- **FR-320** Missing or malformed authentication configuration fails fast at startup with a message
  naming the missing key.
- **FR-321** The HTTPS port the application listens on is pinned in launch settings so that it
  matches the registered redirect URI.

### Architecture

- **FR-322** All code introduced by this phase resides in the web project. The `Services`, `Data`,
  and `Domain` projects are unmodified.
- **FR-323** An architecture test asserts that no `Microsoft.Identity.*` type is referenced from
  `Services`, `Data`, or `Domain`.
- **FR-324** The existing Phase 2 controller and integration tests continue to pass, using a test
  authentication scheme rather than real tokens.

## Key Entities

None. This phase introduces no persisted state. The signed-in user is represented by a
`ClaimsPrincipal` for the duration of a request and a token cache entry for the duration of a
session.

## Review Checklist

- [ ] Every acceptance scenario maps to at least one automated test
- [ ] No requirement forces a change to the API, Services, Data, or Domain projects
- [ ] No client secret, tenant id, or client id is hard-coded in any committed file
- [ ] The anonymous view is genuinely reachable, so the sign-in transition is demonstrable
