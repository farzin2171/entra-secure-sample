# Spec Kit prompts — Phase 3b

Do **T300** by hand first. Amend the constitution to v1.2.0 with the Article IX addendum from
`phase3b-plan.md`, and complete the Entra ID registration tasks T301–T304. `/speckit.plan` will
otherwise flag the tenant dependency as a constitutional violation, and it will be correct.

## 1. Specify

```
/speckit.specify

Add user sign-in to the web application from feature 002, so that a signed-in person can perform the
write operations that feature 003 closed to unauthenticated callers. This is Phase 3b of 3 and
completes the project.

A visitor browses the programme list and details anonymously. Any page that creates, edits,
publishes, cancels, or deletes requires sign-in with an organizational account, and a visitor who
requests one of those pages is sent to sign in and returned to the page they asked for. Once signed
in, the header shows a circular control containing the person's initials, revealing their display
name and account name and offering sign out. Signing out ends both the local session and the identity
provider session.

The web application calls the API on the signed-in user's behalf, so the API's existing per-endpoint
authorization now applies to a person rather than a service principal. A user whose account lacks the
publish permission can read the programme but is told, clearly and in place, that publishing is not
permitted for their account.

Out of scope: any user or role management inside the application, any local account store, any change
to the API, and any retrieval of profile photos. Initials come from token claims.

Constraints: all new code lives in the web project. The Services, Data, and Domain projects are not
modified, and an architecture test must prove it. No secret is committed.
```

## 2. Clarify

```
/speckit.clarify
```

Expect it to probe: whether details pages are anonymous or gated; what happens to unsaved form data
on a 403; whether hidden controls are considered authorization. The spec answers all three — FR-304,
FR-317, FR-318 — so answer from the spec rather than improvising, and if it asks something the spec
does not cover, add it to the spec rather than to the plan.

## 3. Plan

```
/speckit.plan

Use .NET 10 and Microsoft.Identity.Web with Microsoft.Identity.Web.UI, so that sign-in and sign-out
endpoints come from the framework and no account controller is written.

Authorization is selective, not a global fallback policy: the list and details actions are explicitly
anonymous, the write actions carry [Authorize], and the controller carries [AuthorizeForScopes] so a
missing-consent condition produces a challenge instead of a 500.

Attach the user's access token with a DelegatingHandler registered on the typed client's HttpClient
in the web project, so that no call path can reach the API without a bearer token. Do not inject
token acquisition into the Client project.

Derive initials in a single extension method on ClaimsPrincipal with the fallback ladder
given+family name, then display name, then first character. Views call that method and never index
into claims themselves.

Use in-memory token caching for the sample, with a comment and a README line naming
AddDistributedTokenCaches as the production replacement.

Extend the existing ApiResult type additively with a Forbidden outcome so that 403 is distinguishable
from a generic failure at the call site.

Tests never contact a tenant. Replace the authentication scheme with a test handler and stub token
acquisition, and cover anonymous browse, challenge and return URL, initials rendering, bearer header
presence, and the 403 and 401 paths in process. End-to-end real sign-in is verified manually per a
runbook, not with Playwright against a live tenant.
```

## 4. Tasks

```
/speckit.tasks
```

Compare the generated list against `phase3b-tasks.md`. The two things generators most often omit
here, and that you should add back if missing:

- The architecture test (T310) and the Phase 1/2 regression baseline (T311) written **before** any
  authentication code, so drift fails immediately rather than at review.
- The startup log line printing the effective redirect URI (T317). It costs one line and turns the
  most likely live-demo failure into a five-second diagnosis.

## 5. Implement

```
/speckit.implement
```

Run it in two passes with a commit between:

1. T306–T325 — pipeline, authorization attributes, token attachment. At this commit the application
   authenticates and calls the API successfully, and the header still shows nothing.
2. T326–T347 — identity display, tests, polish.

Splitting it this way matters for the demo. The first commit is the *plumbing* diff and the second is
the *visible* diff, and showing them separately makes the point that the initials in the corner are
cosmetic while the token in the header is the actual security boundary.

## After implementation

```
/speckit.analyze
```

Then walk `docs/phase3b-diff-tour.md` (T346) end to end as a rehearsal, with `jwt.ms` open in a
second tab holding both a Phase 3a application token and a Phase 3b delegated token. Putting the two
side by side — `roles` versus `scp`, no `name` claim versus a `name` claim — is the clearest single
moment available in this whole three-phase demo.
