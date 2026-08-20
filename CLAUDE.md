<!-- SPECKIT START -->
For additional context about technologies to be used, project structure,
shell commands, and other important information, read the current plan:
`specs/004-web-entra-auth/plan.md` (feature `004-web-entra-auth`, Phase 3b — gives the Phase 2 web
application a signed-in human via Microsoft Entra ID OpenID Connect (`Microsoft.Identity.Web` /
`Microsoft.Identity.Web.UI`); activates three Phase 2 seams left inert for this purpose
(`ApiTokenHandler`, `IUserPermissions`, `_UserNav.cshtml`) rather than reshaping them; delegated
access tokens carry the same `EventPrograms.Read`/`.Write`/`.Publish`/`.Cancel` permission vocabulary
Phase 3a defined, now assignable to users/groups as well as service principals; no change to the
Event Programs API).
Supporting artifacts: `specs/004-web-entra-auth/{spec.md,research.md,data-model.md,quickstart.md,contracts/}`.
Previous features: `specs/003-api-entra-id/` (secures the API with app-only auth — this feature's
prerequisite and unchanged dependency), `specs/002-events-web-client/` (the MVC front end this
feature adds sign-in to), `specs/001-events-api/` (the API both secure).
<!-- SPECKIT END -->
