# Feature Specification: Event Programs API

**Feature Branch**: `feature/001-events-api`
**Status**: Draft
**Phase**: 1 of 3

## Summary

An HTTP API for managing *event programs* — the schedule of conferences, workshops, and webinars
an organization runs. It supports creating, browsing, updating, and removing programs, and
enforces the rules that keep a program's schedule coherent. It is the system of record that a
web front end (Phase 2) will consume and that Entra ID will protect (Phase 3).

## User Scenarios

### Primary story

An event coordinator maintains the organization's programme of events. She adds a new workshop
with a title, description, venue, capacity, and a start and end date. She reviews the full list
to check for scheduling collisions, corrects a typo in a description, raises the capacity when
demand grows, publishes it when the details are locked, and cancels it if the speaker withdraws.

### Acceptance scenarios

1. **Given** an empty catalogue, **When** the coordinator creates a program with valid details,
   **Then** it is assigned a unique identifier, recorded as a draft, and returned with a link to
   its own address.
2. **Given** several existing programs, **When** the coordinator requests the catalogue,
   **Then** all programs are returned, most recently starting first, with paging information.
3. **Given** an existing program, **When** the coordinator requests it by its identifier,
   **Then** its full details are returned.
4. **Given** a program in draft, **When** the coordinator changes its description and capacity,
   **Then** the changes persist and the modification timestamp advances.
5. **Given** a program in draft with a complete set of details, **When** the coordinator
   publishes it, **Then** its status becomes published.
6. **Given** a published program, **When** the coordinator cancels it, **Then** its status
   becomes cancelled and it remains visible in the catalogue.
7. **Given** an existing program, **When** the coordinator deletes it, **Then** it no longer
   appears in the catalogue and requesting it directly reports that it does not exist.

### Edge cases

- Requesting, updating, or deleting an identifier that does not exist → reported as not found.
- Creating a program whose end precedes its start → rejected with an explanation naming the
  offending fields.
- Creating a program that starts in the past → rejected.
- Capacity of zero or negative → rejected.
- A title longer than 200 characters or blank → rejected.
- Publishing a program that is already published → rejected as a state conflict, not an error.
- Cancelling a program that is already cancelled → rejected as a state conflict.
- Editing a cancelled program → rejected as a state conflict.
- Filtering the catalogue by a status value that is not recognised → rejected with the list of
  valid values.
- Requesting a page beyond the last → an empty page, not an error.

## Requirements

### Functional

- **FR-001** The system MUST let a user create an event program with a title, description,
  location, capacity, start date, and end date.
- **FR-002** The system MUST assign each program a unique identifier on creation.
- **FR-003** The system MUST record each program as a draft on creation.
- **FR-004** The system MUST record when each program was created and when it was last modified.
- **FR-005** The system MUST return the full catalogue of programs, ordered by start date
  descending, in pages of a caller-specified size.
- **FR-006** The system MUST let a caller filter the catalogue by status.
- **FR-007** The system MUST let a caller filter the catalogue by a free-text match on title or
  location.
- **FR-008** The system MUST return a single program by its identifier.
- **FR-009** The system MUST let a user update the title, description, location, capacity, start
  date, and end date of a program that is not cancelled.
- **FR-010** The system MUST let a user transition a draft program to published.
- **FR-011** The system MUST let a user transition a draft or published program to cancelled.
- **FR-012** The system MUST reject any transition not described in FR-010 and FR-011 as a state
  conflict.
- **FR-013** The system MUST let a user delete a program.
- **FR-014** The system MUST reject a program whose end date is not strictly after its start date.
- **FR-015** The system MUST reject a program whose start date is in the past at creation time.
- **FR-016** The system MUST reject a title that is blank or exceeds 200 characters, a
  description exceeding 2000 characters, a location that is blank or exceeds 200 characters, and
  a capacity below 1 or above 100000.
- **FR-017** The system MUST report every failure in a single consistent error shape that names
  the failing fields.
- **FR-018** The system MUST start with a set of realistic sample programs already present so
  the API is demonstrable immediately.
- **FR-019** The system MUST publish a machine-readable description of its endpoints and an
  interactive page for exercising them.

### Explicitly out of scope for this phase

- Authentication and authorization of any kind (Phase 3)
- Any user interface (Phase 2)
- Attendee registration, ticketing, or payments
- Durable storage surviving a restart
- Notifications, email, or calendar integration
- Recurring or multi-session programs
- Soft delete or audit history

### Key entities

- **Event Program** — a scheduled event the organization runs. Carries a title, description,
  location, capacity, a start and end date, a lifecycle status, and creation/modification
  timestamps.
- **Program Status** — one of *draft*, *published*, or *cancelled*. Governs which changes are
  permitted.

## Review checklist

- [ ] No implementation detail (frameworks, packages, HTTP verbs) appears above
- [ ] Every requirement is testable
- [ ] Every acceptance scenario maps to at least one requirement
- [ ] Scope boundaries with Phases 2 and 3 are explicit
- [ ] No `[NEEDS CLARIFICATION]` markers remain
