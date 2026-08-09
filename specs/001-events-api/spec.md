# Feature Specification: Event Programs API

**Feature Branch**: `001-events-api`
**Created**: 2026-08-09
**Status**: Draft
**Input**: User description: "Event Programs API (from docs/spec.md) — an HTTP API for managing event programs: the schedule of conferences, workshops, and webinars an organization runs. Supports creating, browsing, updating, and removing programs, and enforces the rules that keep a program's schedule coherent. Phase 1 of 3: it is the system of record that a web front end (Phase 2) will consume and that Entra ID will protect (Phase 3)."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Build and browse the catalogue (Priority: P1)

An event coordinator maintains the organization's programme of events. She adds a new workshop
with a title, description, venue, capacity, and a start and end date. She then reviews the full
catalogue — newest-starting first, page by page — and opens any single program to check its
details, for example to spot scheduling collisions.

**Why this priority**: Creating and viewing programs is the system of record's reason to exist.
Without it there is nothing for the later phases (web front end, Entra ID protection) to consume
or protect.

**Independent Test**: Can be fully tested by creating several programs with valid details, then
listing the catalogue and retrieving one program by its identifier. Delivers a working, browsable
event catalogue on its own.

**Acceptance Scenarios**:

1. **Given** an empty catalogue, **When** the coordinator creates a program with valid details,
   **Then** it is assigned a unique identifier, recorded as a draft, and returned with a link to
   its own address.
2. **Given** several existing programs, **When** the coordinator requests the catalogue,
   **Then** all programs are returned, most recently starting first, with paging information.
3. **Given** an existing program, **When** the coordinator requests it by its identifier,
   **Then** its full details are returned.
4. **Given** a fresh start of the system, **When** anyone requests the catalogue, **Then** a set
   of realistic sample programs is already present, so the catalogue is demonstrable immediately.

---

### User Story 2 - Keep program details correct (Priority: P2)

The coordinator corrects a typo in a program's description and raises its capacity when demand
grows. Invalid details — impossible dates, blank titles, absurd capacities — are refused with an
explanation that names exactly which fields are wrong, so mistakes never enter the catalogue.

**Why this priority**: Event details change constantly before an event runs; a catalogue that
cannot be corrected, or that silently accepts incoherent schedules, loses the trust of everyone
who reads it.

**Independent Test**: Can be tested independently by updating an existing program's description
and capacity and confirming the changes persist, then submitting invalid values and confirming
each is rejected with the offending fields named.

**Acceptance Scenarios**:

1. **Given** a program in draft, **When** the coordinator changes its description and capacity,
   **Then** the changes persist and the modification timestamp advances.
2. **Given** any create or update attempt whose end date is not after its start date, **When**
   it is submitted, **Then** it is rejected with an explanation naming the offending fields.
3. **Given** a create attempt whose start date is in the past, **When** it is submitted,
   **Then** it is rejected.
4. **Given** a title that is blank or over 200 characters, or a capacity below 1, **When** it is
   submitted, **Then** it is rejected with the failing fields named.

---

### User Story 3 - Manage the program lifecycle (Priority: P3)

When a program's details are locked, the coordinator publishes it. If the speaker withdraws, she
cancels it — whether it was still a draft or already published. Cancelled programs stay visible
in the catalogue as a record, but can no longer be edited, and the system refuses transitions
that make no sense (publishing twice, cancelling twice, editing a cancelled program).

**Why this priority**: The lifecycle rules keep the catalogue honest — readers can tell a
confirmed event from a tentative or withdrawn one — but the catalogue is already useful for
drafting and browsing without them.

**Independent Test**: Can be tested independently by taking one program through
draft → published → cancelled and confirming each permitted transition succeeds, each forbidden
transition is refused as a state conflict, and the cancelled program remains visible but
uneditable.

**Acceptance Scenarios**:

1. **Given** a program in draft with a complete set of details, **When** the coordinator
   publishes it, **Then** its status becomes published.
2. **Given** a published program, **When** the coordinator cancels it, **Then** its status
   becomes cancelled and it remains visible in the catalogue.
3. **Given** a program that is already published, **When** the coordinator publishes it again,
   **Then** the attempt is refused as a state conflict, not a validation error.
4. **Given** a cancelled program, **When** the coordinator tries to edit or cancel it,
   **Then** the attempt is refused as a state conflict.

---

### User Story 4 - Find and prune programs (Priority: P4)

As the catalogue grows, the coordinator narrows the list by status or by a free-text match on
title or location, and permanently removes programs that were created by mistake. A removed
program disappears from the catalogue, and asking for it directly reports that it does not
exist.

**Why this priority**: Filtering and deletion are conveniences that matter only once the
catalogue has enough entries to need them; every earlier story works without them.

**Independent Test**: Can be tested independently by seeding programs with varied statuses,
titles, and locations, filtering by each criterion, deleting one program, and confirming it is
gone from both the catalogue and direct retrieval.

**Acceptance Scenarios**:

1. **Given** programs in several statuses, **When** the coordinator filters the catalogue by
   one status, **Then** only programs in that status are returned.
2. **Given** programs with varied titles and locations, **When** the coordinator supplies a
   free-text term, **Then** only programs whose title or location matches are returned.
3. **Given** an existing program, **When** the coordinator deletes it, **Then** it no longer
   appears in the catalogue and requesting it directly reports that it does not exist.

---

### Edge Cases

- Requesting, updating, or deleting an identifier that does not exist → reported as not found.
- Creating a program whose end precedes its start → rejected with an explanation naming the
  offending fields.
- Creating a program that starts in the past → rejected.
- Capacity of zero or negative → rejected.
- A title longer than 200 characters or blank → rejected.
- Publishing a program that is already published → rejected as a state conflict, not a
  validation error.
- Cancelling a program that is already cancelled → rejected as a state conflict.
- Editing a cancelled program → rejected as a state conflict.
- Filtering the catalogue by a status value that is not recognised → rejected with the list of
  valid values.
- Requesting a page beyond the last → an empty page, not an error.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST let a user create an event program with a title, description,
  location, capacity, start date, and end date.
- **FR-002**: The system MUST assign each program a unique identifier on creation.
- **FR-003**: The system MUST record each program as a draft on creation.
- **FR-004**: The system MUST record when each program was created and when it was last
  modified.
- **FR-005**: The system MUST return the full catalogue of programs, ordered by start date
  descending, in pages of a caller-specified size.
- **FR-006**: The system MUST let a caller filter the catalogue by status.
- **FR-007**: The system MUST let a caller filter the catalogue by a free-text match on title
  or location.
- **FR-008**: The system MUST return a single program by its identifier.
- **FR-009**: The system MUST let a user update the title, description, location, capacity,
  start date, and end date of a program that is not cancelled.
- **FR-010**: The system MUST let a user transition a draft program to published.
- **FR-011**: The system MUST let a user transition a draft or published program to cancelled.
- **FR-012**: The system MUST reject any transition not described in FR-010 and FR-011 as a
  state conflict.
- **FR-013**: The system MUST let a user delete a program.
- **FR-014**: The system MUST reject a program whose end date is not strictly after its start
  date.
- **FR-015**: The system MUST reject a program whose start date is in the past at creation
  time.
- **FR-016**: The system MUST reject a title that is blank or exceeds 200 characters, a
  description exceeding 2000 characters, a location that is blank or exceeds 200 characters,
  and a capacity below 1 or above 100000.
- **FR-017**: The system MUST report every failure in a single consistent error shape that
  names the failing fields.
- **FR-018**: The system MUST start with a set of realistic sample programs already present so
  the catalogue is demonstrable immediately.
- **FR-019**: The system MUST publish a machine-readable description of its operations and an
  interactive page for exercising them.

### Out of Scope for This Phase

- Authentication and authorization of any kind (Phase 3)
- Any user interface (Phase 2)
- Attendee registration, ticketing, or payments
- Durable storage surviving a restart
- Notifications, email, or calendar integration
- Recurring or multi-session programs
- Soft delete or audit history

### Key Entities

- **Event Program**: A scheduled event the organization runs. Carries a title, description,
  location, capacity, a start and end date, a lifecycle status, and creation/modification
  timestamps.
- **Program Status**: One of *draft*, *published*, or *cancelled*. Governs which changes are
  permitted: drafts may be edited and published, published programs may be edited and
  cancelled, cancelled programs are read-only.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A coordinator can create a program and see it appear in the catalogue in a single
  uninterrupted interaction taking under one minute.
- **SC-002**: 100% of submissions with invalid details (dates, title, description, location, or
  capacity) are refused, and every refusal names the specific failing fields.
- **SC-003**: 100% of forbidden lifecycle transitions (re-publishing, re-cancelling, editing a
  cancelled program) are refused as state conflicts, and no forbidden transition ever alters a
  stored program.
- **SC-004**: Catalogue and single-program requests complete in under one second for a
  catalogue of up to 1,000 programs.
- **SC-005**: A developer who has never seen the system can discover every available operation
  and successfully exercise each one using only the published interactive description, without
  reading source code or asking for help.
- **SC-006**: The system is demonstrable immediately after starting: the catalogue is non-empty
  on first request, with no manual data entry required.

## Assumptions

- A single kind of user (the event coordinator) uses the system in this phase; there are no
  roles or permissions until Phase 3 adds Entra ID protection.
- Data lives in memory only; losing all programs on restart is acceptable for this phase, and
  the seeded sample programs make the system demonstrable again after every restart.
- Start and end dates are points in time (date and time), and "starts in the past" is judged
  against the moment of creation.
- Paging uses conventional defaults: a caller-specified page size with a sensible default
  (e.g., 20) and an upper bound to protect the service; a request beyond the last page returns
  an empty page.
- Free-text filtering is a simple case-insensitive substring match on title and location;
  relevance ranking and fuzzy matching are not required.
- Deletion is permanent (hard delete); the out-of-scope list explicitly excludes soft delete
  and audit history.
- Error messages are in English only for this phase.
