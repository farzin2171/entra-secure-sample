# Spec Kit prompts — Phase 2

Do **T101** by hand first — amend the constitution to v1.1.0 with the Article I addendum from
`phase2-plan.md`. If you skip it, `/speckit.plan` will flag the new `Contracts` project as a
constitutional violation, and it will be right to.

## 1. Specify

```
/speckit.specify

Build a server-rendered web application through which an event coordinator manages the programme
of events, consuming the Event Programs API from feature 001. This is Phase 2 of 3; Phase 3
secures both applications with Microsoft Entra ID.

The application holds no data of its own. Everything it displays comes from the API.

The coordinator opens the site and sees the catalogue laid out — each event with dates, venue,
capacity, and a badge showing draft, published, or cancelled. She pages through it, filters by
status, and searches by text over title and location; her filter, search, and page position are
reflected in the address so a view can be bookmarked and shared. She opens a program to see full
details and the actions legal for its current status. She creates and edits programs through
forms. She publishes drafts, cancels programs, and deletes them — cancel and delete both require
explicit confirmation.

Feedback matters more than features here. When the API rejects input, the messages appear against
the fields they concern and her input is preserved. When she attempts an action that is no longer
legal — publishing something just cancelled — she gets a readable explanation naming the current
status, not an error page. Every successful change is confirmed by a message on the page she
lands on. A missing program and an unreachable API each get their own actionable page. Exception
detail, stack traces, and raw API payloads are never shown.

State-changing submissions are protected against cross-site request forgery. The API address
comes from configuration. The layout works at tablet and phone widths, and carries a navigation
region reserved for the signed-in user, showing an unauthenticated placeholder in this phase.

Edge cases to cover: API unreachable or timing out; a program opened by an identifier that no
longer exists; a form submitted twice; a page number past the last; a genuinely empty catalogue
versus a filter that matched nothing, which are different empty states; a cancelled program,
whose edit and publish actions must be absent rather than present-but-failing.

Out of scope for this phase: authentication, sign-in, sign-out, or tokens of any kind; hiding
actions based on who the user is — actions are gated by program status only in this phase; any
database, cache, or persisted state in the web application; attendee-facing views or registration;
localisation; real-time updates.
```

Run `/speckit.clarify` and settle anything it raises before planning.

## 2. Plan

```
/speckit.plan

ASP.NET Core 10 MVC with Razor views — not a SPA, because Phase 3's OIDC flow is far clearer
server-side. Bootstrap 5 from a local copy with no build step; the sample teaches auth, not
tooling. Autofac via a WebModule, consistent with Phase 1.

First, refactor Phase 1: extract the DTOs from EntraSample.Events.Api/Contracts into a new
EntraSample.Events.Contracts assembly with no project references and no behaviour. Both the API
and the new client reference it. Phase 1's test suites must pass unmodified afterwards.

Then two new projects. EntraSample.Events.Client wraps the API behind IEventProgramApiClient
using a typed HttpClient from IHttpClientFactory, with the Microsoft.Extensions.Http.Resilience
standard handler for retry and timeout. Every method returns an ApiResult discriminated outcome —
success, validation failure carrying a field-to-messages dictionary, not found, conflict carrying
a message, forbidden, unavailable. The API's failure modes are expected traffic, not exceptions:
no HttpRequestException may escape the client. Parse ProblemDetails and ValidationProblemDetails.

EntraSample.Events.Web is the MVC application. It references Client and Contracts and must NOT
reference Api, Services, Data, or Domain — enforce this with an architecture test. Controllers
switch on ApiResult in one central translation method. On a validation failure, copy the errors
dictionary into ModelState by key so the standard Razor tag helpers render the messages against
the right fields; view-model property names must therefore match the DTO property names, and the
mapping must be unit-tested for name alignment.

Two Phase 3 seams, both inert now and both written now:

ApiTokenHandler, a DelegatingHandler registered in the typed client's pipeline, calling
base.SendAsync and nothing else. Phase 3 makes it acquire an on-behalf-of token; the registration
does not change.

IUserPermissions with CanEdit, CanPublish, CanDelete, and DisplayName, injected into views, with
an AllowAllUserPermissions implementation returning true and "Guest". Every action in the views is
guarded by two separate clauses — a status check, which is real now, and a Permissions check,
which is inert now. Keeping them separate from the start means the Phase 3 change does not have to
disentangle them. The user navigation partial renders the placeholder against the same interface
and becomes the sign-in control in Phase 3.

Also write the IsForbidden arm of the ApiResult switch now, unreachable though it is.

Testing: xUnit with WebApplicationFactory and a stubbed HttpMessageHandler so web tests never need
the API process, plus Playwright for the twelve acceptance scenarios against the real API. Keep
Playwright in a separate project excluded from the default dotnet test run, and document the
opt-in command — a browser download cuts against the zero-dependency promise.

Add a solution launch profile starting the API on 7001 and the web app on 7002.
```

## 3. Tasks, check, implement

```
/speckit.tasks
```
```
/speckit.analyze
```

Pay attention to whatever `analyze` says about the `Contracts` extraction — it is the one task
group in this phase that modifies working code, and it is where a coverage gap would hurt most.

```
/speckit.implement
```

## Before you move to Phase 3

Check the phase gate in `phase2-tasks.md`, and specifically confirm the solution still contains
zero `Microsoft.Identity.*` packages, zero `[Authorize]` attributes, and no tenant or client IDs.
Phase 3's whole value as a teaching artifact is that its diff is the complete security story. Any
auth that leaked in early comes back out now.
