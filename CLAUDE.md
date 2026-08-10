<!-- SPECKIT START -->
For additional context about technologies to be used, project structure,
shell commands, and other important information, read the current plan:
`specs/002-events-web-client/plan.md` (feature `002-events-web-client`, .NET 10 / ASP.NET Core
MVC + Razor, typed HttpClient via IHttpClientFactory, Autofac, Bootstrap 5 (no build step),
xUnit + NetArchTest + Playwright (opt-in); constitution v1.1.0 adds the shared
`EntraSample.Events.Contracts` assembly — `Web` must never reference a server assembly).
Supporting artifacts: `specs/002-events-web-client/{spec.md,research.md,data-model.md,quickstart.md,contracts/}`.
Previous feature: `specs/001-events-api/` (the API this client consumes).
<!-- SPECKIT END -->
