# Feature Specification: Event Programs Web Client

**Feature Branch**: `002-events-web-client`
**Created**: 2026-08-10
**Status**: Draft
**Phase**: 2 of 3
**Depends on**: `001-events-api` (phase gate passed)
**Input**: User description: "based on this file docs/phase2-spec"

## Summary

A server-rendered web application through which an event coordinator manages the programme
without touching the API directly. It presents the catalogue, supports the full lifecycle of a
program, and surfaces the API's rules as readable feedback rather than raw error payloads. It
holds no data of its own — every fact it displays comes from the Event Programs API.

In Phase 3 this application becomes the sign-in surface for Microsoft Entra ID and the holder of
the token it presents to the API. Phase 2 builds everything except that, and leaves the places
where it will attach clearly marked.

## Clarifications

### Session 2026-08-10

- Q: Must core flows (including FR-110 confirmations) work with JavaScript disabled? → A: Yes — all flows function without JavaScript; confirmations are server-rendered pages and client-side validation is progressive enhancement only.
- Q: Is the catalogue page size user-selectable in the UI? → A: No — a fixed default (the API's default) is used; a page-size value in a shared address is honoured, but no UI control is offered.
- Q: What accessibility level must the application meet in this phase? → A: None this phase — no accessibility commitments beyond usable tablet/phone widths (FR-119); revisit in a later phase.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Browse and find programs (Priority: P1)

A coordinator opens the site and sees the programme laid out — each event with its dates, venue,
capacity, and a badge showing whether it is a draft, published, or cancelled. She pages through
the catalogue, narrows it by status, and searches by title or venue to find the program she is
looking for. The view she arrives at is captured in the address bar, so she can bookmark it or
share it with a colleague.

**Why this priority**: The catalogue is the entry point for every other journey; without it the
coordinator cannot reach a single program. On its own it already delivers value as a read-only
window onto the programme.

**Independent Test**: With the API holding seeded programs, open the home page and verify the
list, paging, status filter, text search, and shareable address — no create/edit capability
required.

**Acceptance Scenarios**:

1. **Given** the API holds seeded programs, **When** the coordinator opens the home page,
   **Then** the catalogue is displayed with title, dates, location, capacity, and status for
   each program, most recently starting first.
2. **Given** a catalogue larger than one page, **When** the coordinator moves to the next page,
   **Then** the following set is displayed and the current position is indicated.
3. **Given** programs of mixed status, **When** the coordinator filters by a status, **Then**
   only programs of that status are listed and the filter remains visible as applied.
4. **Given** programs at various venues, **When** the coordinator searches for a term, **Then**
   only programs matching in title or location are listed.
5. **Given** an applied filter, search term, and page, **When** the coordinator copies the
   address and opens it elsewhere, **Then** the same view is reproduced.

---

### User Story 2 - View a program's details (Priority: P2)

From the catalogue the coordinator opens a program and sees its full details along with only the
actions that are legal for its current status — a cancelled program offers neither edit nor
publish, rather than offering them and failing.

**Why this priority**: Details are the bridge between browsing and every state-changing action;
the status-gated action set is the visible expression of the API's lifecycle rules.

**Independent Test**: Open seeded programs of each status and verify the details shown and the
exact set of actions offered per status.

**Acceptance Scenarios**:

1. **Given** a program in the catalogue, **When** the coordinator opens it, **Then** its full
   details are shown along with the actions legal for its current status.
2. **Given** a cancelled program, **When** its details are opened, **Then** publish and edit are
   absent, not present-but-failing.

---

### User Story 3 - Create a program (Priority: P2)

The coordinator fills in a form to add a new program to the catalogue. Mistakes are pointed out
against the fields they concern with her input preserved; on success she lands back on the
catalogue with a confirmation naming the new program.

**Why this priority**: Creation is the first state-changing capability and the source of all
catalogue content once seed data is gone.

**Independent Test**: Submit the create form with valid and invalid input and verify the
success path, field-level validation feedback, and input preservation.

**Acceptance Scenarios**:

1. **Given** the create form, **When** the coordinator submits valid details, **Then** the
   program is created, she is returned to the catalogue, and a success message names it.
2. **Given** the create form, **When** she submits an end date before the start date, **Then**
   the form is redisplayed with her input preserved and the message attached to the date fields.

---

### User Story 4 - Edit a program (Priority: P3)

The coordinator opens a program that is not cancelled, corrects its details — a venue change, a
capacity adjustment — and saves. The catalogue reflects the change and a message confirms it.

**Why this priority**: Editing keeps the catalogue accurate but depends on browse, details, and
the validation feedback patterns established by creation.

**Independent Test**: Edit a seeded draft program, save, and verify the change appears in the
catalogue with a confirmation; verify a cancelled program offers no edit.

**Acceptance Scenarios**:

1. **Given** a draft program, **When** she edits and saves it, **Then** the change is reflected
   in the catalogue and a success message confirms it.

---

### User Story 5 - Publish, cancel, and delete (Priority: P3)

The coordinator moves a program through its lifecycle: publishing a draft, cancelling a
published event when a speaker withdraws, deleting one created in error. Destructive actions ask
for confirmation first because they cannot be undone. When the API refuses a transition — say
the program was cancelled by someone else a moment ago — she is told in plain language why the
action is not possible.

**Why this priority**: Lifecycle actions complete the management story but presuppose the
catalogue, details, and feedback plumbing of the earlier stories.

**Independent Test**: Drive seeded programs through publish, cancel, and delete, verifying
confirmations, badge changes, and the readable rejection when a transition is illegal.

**Acceptance Scenarios**:

1. **Given** a draft program, **When** she publishes it, **Then** its badge changes to published.
2. **Given** a published program, **When** she cancels it and confirms, **Then** its badge
   changes to cancelled and the edit action is no longer offered.
3. **Given** any program, **When** she deletes it and confirms, **Then** it disappears from the
   catalogue and a success message confirms the removal.
4. **Given** a program another user cancelled a moment ago, **When** she attempts to publish it,
   **Then** she is told the action is no longer possible for its current status, in plain
   language, and returned to its details.

---

### Edge Cases

- The API is unreachable or times out → a service-unavailable page explaining the API is not
  responding, with a retry link. No stack trace, no raw exception.
- The API returns an unexpected error → the same treatment; the detail is logged, not shown.
- A program is opened by an identifier that no longer exists → a not-found page with a link back
  to the catalogue, not a generic error.
- A form is submitted twice → the second submission is rejected as an invalid request rather
  than silently creating a duplicate.
- A page number beyond the last is requested → the empty state is shown with paging controls
  still usable, not an error.
- The catalogue is genuinely empty → an empty state inviting the coordinator to create the first
  program, distinct from "your filter matched nothing", which offers to clear the filter.
- A cancelled program's details are opened → publish and edit are absent, not present-but-failing.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-101**: The application MUST display the catalogue of programs with title, start and end
  dates, location, capacity, and status.
- **FR-102**: The application MUST page the catalogue and let the coordinator move between pages.
- **FR-103**: The application MUST let the coordinator filter the catalogue by status.
- **FR-104**: The application MUST let the coordinator search the catalogue by text.
- **FR-105**: Filter, search, and page position MUST be reflected in the address so a view can be
  bookmarked and shared.
- **FR-106**: The application MUST display the full details of a single program.
- **FR-107**: The application MUST provide a form to create a program.
- **FR-108**: The application MUST provide a form to edit a program that is not cancelled.
- **FR-109**: The application MUST provide publish, cancel, and delete actions, offering each only
  when it is legal for the program's current status.
- **FR-110**: The application MUST require explicit confirmation before cancelling or deleting.
- **FR-111**: The application MUST validate input in the browser before submission, and MUST NOT
  rely on that validation for correctness.
- **FR-112**: The application MUST render validation failures reported by the API against the
  fields they concern, preserving the coordinator's input.
- **FR-113**: The application MUST render a rejected state transition as a readable message naming
  the current status and why the action is not possible.
- **FR-114**: The application MUST confirm every successful change with a message on the page the
  coordinator lands on.
- **FR-115**: The application MUST present a distinct, actionable page when a program is not found
  and when the API cannot be reached.
- **FR-116**: The application MUST NOT expose exception detail, stack traces, or raw API payloads
  to the coordinator.
- **FR-117**: The application MUST protect every state-changing submission against cross-site
  request forgery.
- **FR-118**: The application MUST read the API's address from configuration, never from a
  compiled-in constant.
- **FR-119**: The application MUST be usable at tablet and phone widths.
- **FR-120**: The application MUST carry a navigation region reserved for the signed-in user,
  showing an unauthenticated placeholder in this phase.
- **FR-121**: Every coordinator flow MUST function with JavaScript disabled: confirmations
  (FR-110) are presented as dedicated server-rendered steps and validation feedback (FR-112)
  is produced by the server. Browser-side validation (FR-111) and any dialogs are progressive
  enhancement only.

*Requirement numbering continues from `001-events-api` (FR-001…) to keep identifiers unique
across phases.*

### Out of Scope for This Phase

- Authentication, sign-in, sign-out, or tokens of any kind (Phase 3)
- Hiding or disabling actions based on who the user is (Phase 3 — actions are gated by program
  *status* only in this phase)
- Any database, cache, or persisted state in the web application
- Attendee-facing views, registration, or a public catalogue
- Localisation beyond a single language
- Real-time updates or notifications
- Accessibility commitments beyond usable tablet and phone widths (FR-119) — deferred to a
  later phase

### Key Entities

- **Event Program**: As defined in `001-events-api`. The web application holds no definition of
  its own; it renders what the API returns.
- **Catalogue Query**: The coordinator's current filter, search term, page, and page size.
  Round-trips through the address bar so views are shareable. Page size is a fixed default
  (the API's default) with no UI control to change it; a page-size value arriving in a shared
  address is honoured.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A coordinator can locate a specific program among 50+ via filter or search and
  open its details in under 30 seconds.
- **SC-002**: A coordinator can create a valid program and see it confirmed in the catalogue in
  under 2 minutes, without assistance or documentation.
- **SC-003**: 100% of validation failures are shown against the field they concern with the
  coordinator's input preserved — no submission ever silently discards typed input.
- **SC-004**: 100% of illegal lifecycle actions result in a plain-language explanation; the
  coordinator is never shown a stack trace, raw error payload, or blank page, including when the
  API is down.
- **SC-005**: Any catalogue view (filter + search + page) reproduced from a shared or bookmarked
  address shows the same result set as the original.
- **SC-006**: All journeys are completable at tablet and phone widths without horizontal
  scrolling or inaccessible controls.
- **SC-007**: Destructive actions (cancel, delete) are never executed without an explicit
  confirmation step — 0 unconfirmed destructive changes.

## Assumptions

- The Event Programs API from `001-events-api` is available, seeded, and is the sole source of
  data; the web application persists nothing of its own.
- A single kind of user — the event coordinator — uses the application in this phase; there are
  no roles or permissions until Phase 3.
- The catalogue's default ordering is by start date, most recently starting first, matching the
  API's default.
- "Usable at tablet and phone widths" means standard responsive breakpoints (~768px and ~375px);
  a native mobile app is out of scope.
- A single language (English) is sufficient for this phase.
- Duplicate-submission protection applies per form token; idempotency across sessions or
  browsers is not required.
- The unauthenticated placeholder in the navigation region (FR-120) is a visual marker only and
  carries no behaviour in this phase.
