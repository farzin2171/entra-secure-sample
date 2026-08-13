<!-- SPECKIT START -->
For additional context about technologies to be used, project structure,
shell commands, and other important information, read the current plan:
`specs/003-api-entra-id/plan.md` (feature `003-api-entra-id`, Phase 3a — secures the Event
Programs API with Microsoft Entra ID app-only authentication via `Microsoft.Identity.Web`;
four independently-grantable permissions (`EventPrograms.Read`/`.Write`/`.Publish`/`.Cancel`)
enforced by `[RequiredScopeOrAppPermission]`; activates the Phase 1
`IEventProgramAuthorizationContext` seam without reshaping it; Postman-testable, no browser
sign-in yet).
Supporting artifacts: `specs/003-api-entra-id/{spec.md,research.md,data-model.md,quickstart.md,contracts/}`.
Previous features: `specs/002-events-web-client/` (MVC front end, still unauthenticated — this
feature does not touch it), `specs/001-events-api/` (the API this feature secures).
<!-- SPECKIT END -->
