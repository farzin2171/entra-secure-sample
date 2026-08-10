# Feature Specification: Event Programs Web Client

**Feature Branch**: `feature/002-events-mvc-client`
**Status**: Draft
**Phase**: 2 of 3
**Depends on**: `001-events-api` (phase gate passed)

## Summary

A server-rendered web application through which an event coordinator manages the programme
without touching the API directly. It presents the catalogue, supports the full lifecycle of a
program, and surfaces the API's rules as readable feedback rather than raw error payloads. It
holds no data of its own — every fact it displays comes from the Event Programs API.

In Phase 3 this application becomes the sign-in surface for Microsoft Entra ID and the holder of
the token it presents to the API. Phase 2 builds everything except that, and leaves the places
where it will attach clearly marked.

## User Scenarios

### Primary story

A coordinator opens the site and sees the programme laid out — each event with its dates, venue,
capacity, and a badge showing whether it is a draft, published, or cancelled. She narrows to
drafts, finds the workshop she started last week, opens it, corrects the venue, and saves. A
confirmation appears at the top of the list. Satisfied, she publishes it, and the badge changes.
Later a speaker withdraws; she cancels the event, confirming first because the action cannot be
undone.

### Acceptance scenarios

1. **Given** the API holds seeded programs, **When** the coordinator opens the home page,
   **Then** the catalogue is displayed with title, dates, location, capacity, and status for
   each program, most recently starting first.
2. **Given** a catalogue larger than one page, **When** the coordinator moves to the next page,
   **Then** the following set is displayed and the current position is indicated.
3. **Given** programs of mixed status, **When** the coordinator filters by a status, **Then**
   only programs of that status are listed and the filter remains visible as applied.
4. **Given** programs at various venues, **When** the coordinator searches for a term, **Then**
   only programs matching in title or location are listed.
5. **Given** a program in the catalogue, **When** the coordinator opens it, **Then** its full
   details are shown along with the actions legal for its current status.
6. **Given** the create form, **When** the coordinator submits valid details, **Then** the
   program is created, she is returned to the catalogue, and a success message names it.
7. **Given** the create form, **When** she submits an end date before the start date, **Then**
   the form is redisplayed with her input preserved and the message attached to the date fields.
8. **Given** a draft program, **When** she edits and saves it, **Then** the change is reflected
   in the catalogue and a success message confirms it.
9. **Given** a draft program, **When** she publishes it, **Then** its badge changes to published.
10. **Given** a published program, **When** she cancels it and confirms, **Then** its badge
    changes to cancelled and the edit action is no longer offered.
11. **Given** any program, **When** she deletes it and confirms, **Then** it disappears from the
    catalogue and a success message confirms the removal.
12. **Given** a program another user cancelled a moment ago, **When** she attempts to publish it,
    **Then** she is told the action is no longer possible for its current status, in plain
    language, and returned to its details.

### Edge cases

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

## Requirements

### Functional

- **FR-101** The application MUST display the catalogue of programs with title, start and end
  dates, location, capacity, and status.
- **FR-102** The application MUST page the catalogue and let the coordinator move between pages.
- **FR-103** The application MUST let the coordinator filter the catalogue by status.
- **FR-104** The application MUST let the coordinator search the catalogue by text.
- **FR-105** Filter, search, and page position MUST be reflected in the address so a view can be
  bookmarked and shared.
- **FR-106** The application MUST display the full details of a single program.
- **FR-107** The application MUST provide a form to create a program.
- **FR-108** The application MUST provide a form to edit a program that is not cancelled.
- **FR-109** The application MUST provide publish, cancel, and delete actions, offering each only
  when it is legal for the program's current status.
- **FR-110** The application MUST require explicit confirmation before cancelling or deleting.
- **FR-111** The application MUST validate input in the browser before submission, and MUST NOT
  rely on that validation for correctness.
- **FR-112** The application MUST render validation failures reported by the API against the
  fields they concern, preserving the coordinator's input.
- **FR-113** The application MUST render a rejected state transition as a readable message naming
  the current status and why the action is not possible.
- **FR-114** The application MUST confirm every successful change with a message on the page the
  coordinator lands on.
- **FR-115** The application MUST present a distinct, actionable page when a program is not found
  and when the API cannot be reached.
- **FR-116** The application MUST NOT expose exception detail, stack traces, or raw API payloads
  to the coordinator.
- **FR-117** The application MUST protect every state-changing submission against cross-site
  request forgery.
- **FR-118** The application MUST read the API's address from configuration, never from a
  compiled-in constant.
- **FR-119** The application MUST be usable at tablet and phone widths.
- **FR-120** The application MUST carry a navigation region reserved for the signed-in user,
  showing an unauthenticated placeholder in this phase.

### Explicitly out of scope for this phase

- Authentication, sign-in, sign-out, or tokens of any kind (Phase 3)
- Hiding or disabling actions based on who the user is (Phase 3 — actions are gated by program
  *status* only in this phase)
- Any database, cache, or persisted state in the web application
- Attendee-facing views, registration, or a public catalogue
- Localisation beyond a single language
- Real-time updates or notifications

### Key entities

- **Event Program** — as defined in `001-events-api`. The web application holds no definition of
  its own; it renders what the API returns.
- **Catalogue Query** — the coordinator's current filter, search term, page, and page size.
  Round-trips through the address bar so views are shareable.

## Review checklist

- [ ] No implementation detail (frameworks, view engines, HTTP clients) appears above
- [ ] Every requirement is testable through the browser
- [ ] Every acceptance scenario maps to at least one requirement
- [ ] Nothing here presumes an authenticated user
- [ ] No `[NEEDS CLARIFICATION]` markers remain
