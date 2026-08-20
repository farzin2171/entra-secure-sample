# Feature Specification: Web Front-End Authentication

**Feature Branch**: `004-web-entra-auth`
**Created**: 2026-08-13
**Status**: Draft
**Input**: User description: "Web Front-End Authentication (Phase 3b): give the Phase 2 web application a
signed-in human via Microsoft Entra ID OpenID Connect, exchanging the session for delegated access
tokens to call the now-secured Event Programs API"

## Summary

The web application currently calls the Event Programs API anonymously, which no longer works once the
API is closed to unauthenticated callers. This feature gives the web application a signed-in human. A
visitor browses the programme anonymously, signs in with their organizational account when they want to
change something, sees their own initials in the header once signed in, and can sign out again.

Underneath, the web application exchanges the signed-in user's session for an access token scoped to the
API and attaches it to every outbound call, so the API's existing permission rules apply to a *person*
rather than a *service principal*, with no change to the API itself.

## Non-Goals

- No user or role management inside the application. Group and role assignment happens in Entra ID.
- No local account store, no password handling, no registration flow.
- No B2C, no external identity providers, no multi-tenant sign-in. Single tenant, work accounts only.
- No profile photo retrieval from Microsoft Graph. Initials are derived from token claims.
- No change to the Event Programs API, or to the Services, Data, or Domain layers it depends on. If this
  feature appears to need an API change, that need is out of scope here and must be raised separately.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Browse anonymously, sign in to contribute (Priority: P1)

A coordinator opens the events site without signing in and browses the published programme, because she
often shares that link with colleagues who only need to read it. When she needs to add a workshop, she
clicks **Sign in**, authenticates with her work account, and lands back on the page she was heading for.
She creates the workshop, publishes it, and signs out at the end of the day; reopening the site shows the
anonymous view again.

**Why this priority**: This is the baseline the whole feature exists to deliver — anonymous read access
must keep working exactly as before, and the sign-in transition must be seamless enough that a live demo
can show it without friction. Without this, the site is either fully locked down (breaking the anonymous
sharing use case) or still effectively open (defeating the point of Phase 3a).

**Independent Test**: Load the programme list with no session — confirm it renders read-only with a
**Sign in** control and no write controls. Request a page that creates, edits, publishes, or cancels a
program — confirm a redirect to Entra ID rather than an error. Complete sign-in — confirm arrival at the
originally requested page, not the home page. Create and publish a program — confirm success. Sign out —
confirm return to the anonymous view and that pressing Back does not restore the authenticated page.

**Acceptance Scenarios**:

1. **Given** no signed-in session, **When** a visitor requests the programme list, **Then** it is
   returned and rendered read-only, with a **Sign in** control in the header and no create, edit,
   publish, cancel, or delete controls.
2. **Given** no signed-in session, **When** a visitor requests a page that creates, edits, publishes, or
   cancels a program, **Then** the visitor is redirected to Entra ID to authenticate rather than shown an
   error.
3. **Given** a visitor was redirected to authenticate from a specific page, **When** authentication
   succeeds, **Then** the visitor arrives at that originally requested page, not the home page.
4. **Given** a signed-in user holding the publish permission, **When** that user publishes a program,
   **Then** the API confirms success and the UI reflects it.
5. **Given** a signed-in session, **When** the user signs out, **Then** the local session and the Entra
   ID session both end, the anonymous view is shown, and pressing Back afterward does not display a
   previously rendered authenticated page.

---

### User Story 2 - See who is signed in (Priority: P2)

Once signed in, a user sees their own initials in the header, so anyone looking at the screen — including
the signed-in user themselves during a demo — can tell at a glance that they are authenticated and as
whom.

**Why this priority**: Visible identity is what makes the sign-in transition legible rather than invisible
plumbing; it matters for user confidence and for demonstrating the feature, but the site is still
functional without it if User Story 1 is in place.

**Independent Test**: Sign in with an account whose token carries given/family name claims and confirm
two uppercase initials appear. Sign in with an account that only carries a display name and confirm
initials are still derived (one initial for a single-word name). Hover or open the header control and
confirm the display name and account name are shown along with a **Sign out** option. Confirm the same
header position shows **Sign in** when no one is authenticated.

**Acceptance Scenarios**:

1. **Given** a signed-in user whose token carries given and family name claims, **When** the header
   renders, **Then** exactly two uppercase initials are shown.
2. **Given** a signed-in user whose token carries only a display name, **When** the header renders,
   **Then** initials are still derived from that name, with a single initial shown for a single-word
   name, and the control is never blank.
3. **Given** a signed-in user, **When** the header control is hovered or opened, **Then** the user's
   display name and account name are shown, along with a **Sign out** option.
4. **Given** no signed-in user, **When** the header renders, **Then** the same position shows a
   **Sign in** control instead.

---

### User Story 3 - Clear boundaries when permission or session is missing (Priority: P3)

A signed-in user whose account has read-only access finds that the programme list renders normally but
that publishing is refused with a clear message rather than a crash. Separately, when a session has
expired or a needed permission hasn't been consented to yet, the user is asked to sign in or consent
again instead of hitting an error page.

**Why this priority**: This governs the experience at the edges — permission denial, session expiry,
incremental consent — which matter for correctness and trust but build on top of User Stories 1 and 2
rather than blocking them.

**Independent Test**: Sign in as a user without the publish permission and attempt to publish — confirm a
clear in-app message on the same page, with no data loss and no unhandled exception. Simulate an expired
session and request a protected page — confirm a re-challenge rather than a failure at the point of
calling the API. Simulate a required scope that hasn't been consented to — confirm a re-challenge for
consent rather than a server error.

**Acceptance Scenarios**:

1. **Given** a signed-in user without the publish permission, **When** that user attempts to publish a
   program, **Then** the action is refused with an in-app message stating the action is not permitted for
   their account, on the page they were on, without losing any data they had entered.
2. **Given** a signed-in user whose session cookie has expired, **When** the next request to a protected
   page is made, **Then** the request re-challenges for sign-in rather than failing at the point of
   calling the API.
3. **Given** a signed-in user missing consent for a required API scope, **When** a protected action is
   attempted, **Then** the user is re-challenged for consent rather than shown a server error.
4. **Given** an authenticated request that the API rejects as unauthenticated (401), **When** that
   response is received, **Then** the application re-challenges the user for sign-in.

---

### Edge Cases

- No client secret, tenant id, or client id appears anywhere in the committed source tree; the
  application fails at startup with a message naming the missing configuration key if authentication
  configuration is missing or malformed.
- Controls for actions a signed-in user cannot perform are hidden where the token makes that
  determinable, but a hidden control is a courtesy only — the API's own permission check is what actually
  prevents the action, and a request made by directly invoking a hidden action must still be refused.
- A single-word display name still produces exactly one initial rather than an empty or malformed
  control.
- Existing anonymous-read behavior and existing automated tests for the programme list and details pages
  continue to pass unmodified.

## Requirements *(mandatory)*

### Functional Requirements

**Authentication**

- **FR-001**: The web application MUST authenticate users against a single Entra ID tenant using an
  industry-standard federated sign-in flow, without collecting or storing a password itself.
- **FR-002**: The application MUST provide sign-in and sign-out entry points without a hand-written
  account-management screen or local credential store.
- **FR-003**: Signing out MUST end both the local application session and the corresponding session at
  Entra ID.
- **FR-004**: Authentication MUST be applied selectively: the programme list and program details pages
  MUST remain reachable anonymously; every page that creates, edits, publishes, cancels, or deletes a
  program MUST require authentication.
- **FR-005**: When an unauthenticated visitor is challenged to sign in from a specific page, the
  application MUST return that visitor to the originally requested page after successful sign-in.
- **FR-006**: Pages that require authentication MUST be marked non-cacheable so that navigating Back
  after sign-out does not display a previously rendered authenticated page.

**Token acquisition**

- **FR-007**: The application MUST acquire an access token for the Event Programs API on behalf of the
  signed-in user, requesting the delegated permissions the API exposes.
- **FR-008**: Every outbound call the application makes to the Event Programs API MUST carry that access
  token; no call path may reach the API without one.
- **FR-009**: A token acquisition failure caused by missing user consent MUST result in a re-challenge for
  consent, not an error page.
- **FR-010**: Tokens MUST be cached per user session, and the caching approach MUST be swappable — the
  default used for development and demos MUST be documented as unsuitable for production use.

**Identity display**

- **FR-011**: The header MUST display a control showing the signed-in user's initials, derived from given
  and family name claims where present.
- **FR-012**: Where given/family name claims are absent, initials MUST be derived from the display name;
  where that yields a single word, a single initial MUST be shown. This control MUST never render empty
  for a signed-in user.
- **FR-013**: The identity control MUST expose the user's display name and account name on hover or when
  opened, and MUST offer a **Sign out** action.
- **FR-014**: When no user is signed in, the same header position MUST show a **Sign in** control instead
  of the identity control.
- **FR-015**: Reading identity claims MUST happen in one identifiable place in the web layer; page
  templates MUST NOT index into the raw claims collection directly.

**Authorization surfacing**

- **FR-016**: An authenticated request that the API rejects as unauthenticated (401) MUST cause the
  application to re-challenge the user for sign-in.
- **FR-017**: An authenticated request that the API rejects as forbidden (403) MUST be surfaced to the
  user, on the page they were on, as a message stating the action is not permitted for their account —
  without discarding any data the user had entered and without an unhandled exception.
- **FR-018**: Controls for actions the signed-in user cannot perform MUST be hidden wherever the token
  makes that determinable, but such hiding MUST be treated as a courtesy only, never as the sole
  enforcement point — the API's own check remains authoritative.

**Configuration and secrets**

- **FR-019**: Tenant id, client id, redirect paths, API base address, and requested API scopes MUST live
  in application configuration (e.g., `appsettings.json`); the client secret MUST live only in a
  developer-local secret store or environment variables, never in a committed file.
- **FR-020**: Missing or malformed authentication configuration MUST cause the application to fail fast at
  startup with a message naming the missing configuration key.
- **FR-021**: The HTTPS port the application listens on MUST be fixed in its launch configuration so that
  it matches the redirect URI registered with Entra ID.

**Architecture**

- **FR-022**: All code introduced by this feature MUST reside in the web project; the Services, Data, and
  Domain projects MUST remain unmodified.
- **FR-023**: An automated architecture test MUST assert that no identity-provider-specific type is
  referenced from the Services, Data, or Domain projects.
- **FR-024**: Existing controller and integration tests from the prior (unauthenticated) version of the
  web application MUST continue to pass, using a test authentication scheme rather than real Entra ID
  tokens.

### Key Entities

None. This feature introduces no persisted state. The signed-in user is represented by a claims-bearing
principal for the duration of a request, and by a token cache entry for the duration of a session; neither
is stored by this feature beyond the session's lifetime.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Anonymous visitors can view the full programme list and program details without completing
  any sign-in step, on every visit.
- **SC-002**: A visitor who is challenged to sign in from a specific page reaches that same page after
  completing sign-in, not an unrelated page, in 100% of observed sign-in flows.
- **SC-003**: Every signed-in user sees a non-blank identity indicator in the header, regardless of which
  name claims their account happens to carry.
- **SC-004**: Every attempt at an action the signed-in user's account is not permitted to perform results
  in an in-app explanation rather than a crash, a blank page, or a lost form entry.
- **SC-005**: No deployment of the application requires a secret value to be present in the committed
  source tree; a missing configuration value is caught at startup, before any request is served.
- **SC-006**: An expired session or a missing consent grant is resolved by re-authenticating or
  re-consenting, with zero unhandled-error pages observed across those paths.

## Assumptions

- Single Entra ID tenant, work/school accounts only — no B2C, no external identity providers, no
  multi-tenant sign-in, consistent with the stated non-goals.
- The delegated API permissions this feature requests already exist on the Event Programs API from the
  prior phase that secured it; defining or changing those permissions is out of scope here.
- Profile photos are out of scope; initials are derived entirely from token claims already present at
  sign-in, with no additional call to a directory service.
- Group and role assignment is managed entirely in Entra ID; this feature reads the resulting claims but
  builds no assignment UI.
- The in-memory token cache is an acceptable default for development and demo use; production deployment
  is expected to swap in a distributed cache, which this feature documents but does not build.
- The prior (unauthenticated) version of the web application's automated tests continue to run against a
  test authentication scheme, so they remain independent of a live Entra ID tenant.

## Review Checklist

- [ ] Every acceptance scenario maps to at least one automated test
- [ ] No requirement forces a change to the Event Programs API, Services, Data, or Domain projects
- [ ] No client secret, tenant id, or client id is hard-coded in any committed file
- [ ] The anonymous view is genuinely reachable, so the sign-in transition is demonstrable
