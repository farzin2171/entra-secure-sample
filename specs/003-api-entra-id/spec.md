# Feature Specification: Secure Event Programs API with Microsoft Entra ID

**Feature Branch**: `003-api-entra-id`
**Created**: 2026-08-11
**Status**: Draft
**Input**: User description: "Secure the Event Programs API with Microsoft Entra ID app-only authentication (client credentials flow), Postman-testable, per-endpoint app roles (Read/Write/Publish/Cancel) with delegated-scope seam for future Phase 3b"

## Clarifications

### Session 2026-08-11

- Q: Should this feature build any custom admin-facing capability for granting/revoking the four permissions, or is that entirely handled by the external identity provider's own administration tooling? → A: Entirely external — permissions are granted/revoked solely through the identity provider's own admin tooling; this feature only enforces whatever grants exist there.
- Q: When a permission is revoked, must a previously-issued credential stop working immediately, or is it acceptable that it keeps working until it naturally expires? → A: Eventual — an already-issued credential may keep working until it naturally expires; no real-time revocation check is required.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Authorized service client manages event programs (Priority: P1)

A registered, fully-authorized service client (a non-human, automated caller acting on behalf of a system or integration) can perform every action the Event Programs API exposes: viewing, creating, modifying, removing, publishing, and cancelling event programs.

**Why this priority**: This is the baseline for the feature to have any value — once the API is secured, legitimate, fully-permissioned callers must still be able to do everything they could before, or the security layer breaks the product.

**Independent Test**: Register one service client with every available permission, obtain a credential for it, and call each category of endpoint (view, create/modify/remove, publish, cancel) — all must succeed.

**Acceptance Scenarios**:

1. **Given** a service client holds full permissions and a valid credential, **When** it requests the list of event programs, **Then** the data is returned successfully.
2. **Given** the same client, **When** it creates, updates, or deletes an event program, **Then** the action succeeds.
3. **Given** the same client, **When** it publishes an existing event program, **Then** the action succeeds.
4. **Given** the same client, **When** it cancels an existing event program, **Then** the action succeeds.

---

### User Story 2 - Anonymous access is blocked (Priority: P1)

Any request to the Event Programs API that does not present a valid credential is rejected, and no event program data or state change is ever exposed to an unidentified caller.

**Why this priority**: This is the core definition of "secured" — without it, none of the fine-grained permission work matters, since the data would still be reachable by anyone.

**Independent Test**: Call each category of endpoint with no credential supplied and confirm every one is rejected as unauthenticated, with no event program data returned.

**Acceptance Scenarios**:

1. **Given** no credential is supplied, **When** any Event Programs API endpoint is called, **Then** the request is rejected as unauthenticated and no event program data is disclosed.
2. **Given** an expired or otherwise invalid credential is supplied, **When** any endpoint is called, **Then** the request is rejected the same way as if no credential had been supplied.

---

### User Story 3 - Fine-grained permission boundaries are enforced (Priority: P2)

A service client that has been granted only a subset of permissions (for example, view-only) can perform the actions it is entitled to, but is blocked from every action outside that grant — including actions on the same resource type.

**Why this priority**: This is the differentiating value of the feature over simple all-or-nothing authentication: it proves that granting a client "view" access does not implicitly grant it the ability to change state, publish, or cancel.

**Independent Test**: Register a second service client with only view permission, obtain its credential, and confirm it can view data but is denied for create/modify/delete/publish/cancel actions, each with a response that clearly indicates "not permitted" rather than "not authenticated."

**Acceptance Scenarios**:

1. **Given** a service client holds only view permission, **When** it requests the list or detail of event programs, **Then** the data is returned successfully.
2. **Given** the same client, **When** it attempts to create, modify, delete, publish, or cancel an event program, **Then** each attempt is denied with a response distinguishable from the "not authenticated" case in Story 2.
3. **Given** a service client holds view and general modify permissions but not the publish permission, **When** it attempts to publish an event program, **Then** the attempt is denied even though modify actions succeed.

---

### User Story 4 - Calling application is identifiable (Priority: P3)

When an authorized service client successfully performs an action, the system can identify which registered application performed it.

**Why this priority**: Useful for audit trails and for demonstrating the security model in action, but not required for the core protection to function.

**Independent Test**: After a service client performs an authorized action, confirm the identity of the calling application is available in association with that action.

**Acceptance Scenarios**:

1. **Given** an authorized service client performs an action, **When** the system processes the request, **Then** the identity of the calling application is recorded or made available in connection with that action.

---

### Edge Cases

- A request presents a credential that is valid but was issued for a different system/resource than this API — the request must be rejected, the same as an invalid credential.
- A service client has been granted permissions in the administration model but those grants have not yet been formally approved by an administrator — the client must be treated as if it has no permissions until approval is completed.
- A client holds the permission needed for one action (e.g., cancel) but not a related one (e.g., publish) on the very same event program — each action is evaluated independently.
- A previously-authorized client has its permissions revoked — any credential already issued to it before the revocation may continue to work until that credential naturally expires; a newly-obtained credential must reflect the revoked permission.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST reject any request to the Event Programs API that does not include a valid, currently-valid credential, without disclosing any event program data.
- **FR-002**: System MUST distinguish, in its response, between "caller is not authenticated" and "caller is authenticated but not permitted to perform this action."
- **FR-003**: System MUST support at least four independently-grantable permissions covering: viewing event programs, creating/modifying/removing event programs, publishing an event program, and cancelling an event program.
- **FR-004**: System MUST enforce each of the four permissions independently per action, such that holding one does not grant any of the others.
- **FR-005**: System MUST support granting permissions to non-human, automated calling applications (no human sign-in required) for this phase of the feature.
- **FR-006**: Permission definitions MUST be structured so that a future capability allowing a signed-in human user to call the API on their own behalf can reuse the same permission names without redefining what each permission allows.
- **FR-007**: System MUST make the identity of the calling application available in connection with any action it successfully performs.
- **FR-008**: Administrators MUST be able to grant or revoke any of the four permissions for a given calling application independently of the others, using the external identity provider's own administration tooling — this feature does not build a custom permissions-management interface.
- **FR-009**: System MUST NOT treat a permission grant as effective until it has been through whatever administrator approval step the organization's identity system requires.
- **FR-010**: Enforcement of this access-control layer MUST NOT require any changes to how event program data is stored, calculated, or otherwise processed for already-authorized calls.

### Key Entities

- **Calling Application (Service Client)**: A registered, non-human caller of the API. Has an identity distinct from any human user, and holds zero or more of the four permissions.
- **Permission**: One of four independently-grantable rights — View, Manage (create/modify/remove), Publish, or Cancel — scoped to event programs.
- **Event Program**: The existing business resource being protected (unchanged by this feature; see prior API work).
- **Administrator Consent**: The organizational approval step that must occur before a granted permission becomes effective for a calling application.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of requests without a valid credential are rejected before any event program data is returned, across every endpoint.
- **SC-002**: A calling application granted only view access can retrieve event program data but is blocked from 100% of create, modify, delete, publish, and cancel attempts.
- **SC-003**: A fully-authorized calling application can complete an entire event program lifecycle (create, view, publish, cancel) using a single set of credentials, with zero additional credential exchanges per action type.
- **SC-004**: Within a five-minute demonstration, an observer can be shown two calling applications with different permission grants producing different (success vs. denied) outcomes for the identical action, proving enforcement is real rather than superficial.
- **SC-005**: Existing behavior for already-authorized calls (data returned, actions performed) is unchanged from before this feature was added — zero regressions in business outcomes for permitted callers.

## Assumptions

- Only automated/service calling applications need to call this API during this phase; interactive sign-in by a human end user is explicitly out of scope and is planned for a later phase.
- The four-permission model (View, Manage, Publish, Cancel) introduced now is intended to be reused unchanged when human user sign-in is added later.
- Verification of this feature is performed using a generic API-testing tool acting as a service client, not through any browser-based front end.
- The organization already has, or will set up, an identity/directory system capable of issuing credentials to registered applications and requiring administrator approval before a granted permission takes effect.
- Existing event program business logic and data are unaffected; this feature adds an access-control layer in front of the existing API surface only.
