# Implementation Plan: Event Programs Web Client

**Feature**: `002-events-mvc-client` | **Spec**: `phase2-spec.md` | **Constitution**: v1.1.0

## Constitution amendment required — read this first

Phase 2 needs the DTOs that Phase 1 put in `EntraSample.Events.Api/Contracts`. Three options
were on the table:

| Option | Cost |
|---|---|
| Duplicate the DTOs in the client | Two definitions drift; a teaching sample that demonstrates drift teaches the wrong thing |
| Client references `EntraSample.Events.Api` | Web app takes a dependency on the whole API host, including its Services and Data graph. Violates the spirit of Article I outright |
| Extract a shared `EntraSample.Events.Contracts` assembly | One new project; both sides reference it; neither references the other |

Take the third. It requires amending Article I, because the constitution as ratified names four
projects and this adds a fifth. **Append this to `constitution.md` and bump to 1.1.0 before
running `/speckit.plan`** — otherwise the plan will be flagged as a violation, correctly.

> ### Article I, addendum — Shared Contracts
>
> A fifth assembly, `EntraSample.Events.Contracts`, holds the request and response DTOs that
> cross the HTTP boundary. It contains data shapes and enums only: no behaviour, no dependencies
> on any other project, and no reference to EF Core or ASP.NET Core.
>
> `EntraSample.Events.Api` and `EntraSample.Events.Client` may both reference it. Nothing else
> may. `Contracts` is not a substitute for `Domain` — Domain holds behaviour and invariants and
> stays server-side; Contracts is the wire format and nothing more.
>
> The web application (`EntraSample.Events.Web`) MUST NOT reference `Api`, `Services`, `Data`,
> or `Domain`. Its only route to data is `Client`, over HTTP.

The last paragraph is the one that matters. It is what makes Phase 3's token flow a real
demonstration rather than a decoration over an in-process call.

## Technical context

| Decision | Choice | Rationale |
|---|---|---|
| App type | ASP.NET Core 10 MVC, Razor views | Mirrors the Equisoft.Apply server-rendered stack; Phase 3's OIDC flow is far clearer server-side than in a SPA |
| Styling | Bootstrap 5, no build step | The sample teaches auth, not tooling. A gulp/SASS pipeline would be noise here |
| API access | Typed `HttpClient` via `IHttpClientFactory` | Gives Phase 3 a `DelegatingHandler` slot with no restructuring |
| Resilience | `Microsoft.Extensions.Http.Resilience` standard handler | Retry and timeout without hand-rolled Polly wiring |
| Serialization | `System.Text.Json`, web defaults | — |
| Error surface | `ProblemDetails` parsed in `Client`, translated to typed results | FR-112, FR-113, FR-116 |
| DI | Autofac, `WebModule` | Article V, consistent with Phase 1 |
| Testing | xUnit + `WebApplicationFactory` with a stubbed API handler; Playwright for the seven headline flows | Browser-level assertions are what FR-101–FR-120 actually claim |

### Constitution check

| Article | Compliance |
|---|---|
| I (amended) | Five projects; `Web → Client → Contracts`; Web references no server assembly |
| II — DbContext containment | Web solution has no EF Core reference at all |
| III, IV — Repository/service | Not applicable; Web has no data layer. `IEventProgramApiClient` is the analogous seam |
| V — Registration | `WebModule.cs` |
| VI — Verifiable | New architecture tests, T106–T108 |
| VII — Contract-first | Consumes `Contracts`; view models are separate from DTOs |
| VIII — Security seam | `ApiTokenHandler` and `IUserPermissions`, both no-op in this phase |
| IX — Demonstrable | `dotnet run` on two projects, or one `dotnet run` with Aspire-style launch profile |
| X — Conventions | branch `feature/002-events-mvc-client` |

## Project structure

```
src/
├── EntraSample.Events.Contracts/            NEW — extracted from Api/Contracts
│   ├── CreateEventProgramRequest.cs
│   ├── UpdateEventProgramRequest.cs
│   ├── EventProgramResponse.cs
│   ├── PagedResponse.cs
│   └── EventProgramStatusDto.cs
├── EntraSample.Events.Client/               NEW
│   ├── IEventProgramApiClient.cs
│   ├── EventProgramApiClient.cs
│   ├── ApiResult.cs                         success | validation | notFound | conflict | forbidden | unavailable
│   ├── Authentication/ApiTokenHandler.cs    no-op in Phase 2
│   └── ServiceCollectionExtensions.cs       AddEventProgramApiClient(config)
└── EntraSample.Events.Web/                  NEW
    ├── Program.cs
    ├── Controllers/EventProgramsController.cs
    ├── Models/
    │   ├── EventProgramListViewModel.cs
    │   ├── EventProgramDetailsViewModel.cs
    │   ├── EventProgramFormViewModel.cs
    │   └── CatalogueQuery.cs
    ├── Security/
    │   ├── IUserPermissions.cs              CanEdit / CanPublish / CanDelete / DisplayName
    │   └── AllowAllUserPermissions.cs       Phase 3 replaces this
    ├── Views/
    │   ├── Shared/{_Layout,_UserNav,_StatusBadge,_Pager,_Alerts}.cshtml
    │   ├── Shared/{NotFound,ServiceUnavailable,Error}.cshtml
    │   └── EventPrograms/{Index,Details,Create,Edit,Delete}.cshtml
    └── Modules/WebModule.cs
tests/
├── EntraSample.Events.Web.UnitTests/
└── EntraSample.Events.Web.UiTests/          Playwright
```

## The client contract

```csharp
public interface IEventProgramApiClient
{
    Task<ApiResult<PagedResponse<EventProgramResponse>>> SearchAsync(CatalogueQuery query, CancellationToken ct);
    Task<ApiResult<EventProgramResponse>> GetByIdAsync(Guid id, CancellationToken ct);
    Task<ApiResult<EventProgramResponse>> CreateAsync(CreateEventProgramRequest request, CancellationToken ct);
    Task<ApiResult> UpdateAsync(Guid id, UpdateEventProgramRequest request, CancellationToken ct);
    Task<ApiResult> PublishAsync(Guid id, CancellationToken ct);
    Task<ApiResult> CancelAsync(Guid id, CancellationToken ct);
    Task<ApiResult> DeleteAsync(Guid id, CancellationToken ct);
}
```

`ApiResult` is a discriminated outcome, not an exception channel. The API's failure modes are
expected traffic, not exceptional: a 409 means the coordinator clicked publish on something that
just got cancelled, and that is a message on a page, not a 500. Controllers switch on the
outcome:

```csharp
return result switch
{
    { IsSuccess: true }        => RedirectToAction(nameof(Index)).WithSuccess("Program published."),
    { IsValidationFailure: true } => RedisplayForm(vm, result.Errors),
    { IsNotFound: true }       => View("NotFound"),
    { IsConflict: true }       => RedirectToDetails(id).WithWarning(result.Message),
    { IsForbidden: true }      => View("AccessDenied"),      // unreachable until Phase 3
    _                          => View("ServiceUnavailable")
};
```

The `IsForbidden` arm is written now and unreachable now. That is deliberate, for the same reason
`IEventProgramAuthorizationContext` exists in Phase 1.

## Validation strategy

Client-side validation uses data annotations on `EventProgramFormViewModel` plus jQuery unobtrusive
validation — enough for FR-111's first clause. The API remains the authority. On a 400, the
`ValidationProblemDetails` `errors` dictionary is copied into `ModelState` by property name, so
FR-112 falls out of the standard Razor tag helpers with no bespoke rendering.

This means DTO property names and view-model property names must match. Where they cannot, the
client maps explicitly and the mapping is unit-tested (T124) — a silent mismatch here shows up as
a validation message that renders nowhere, which is a miserable bug to chase.

## The two Phase 3 seams

**`ApiTokenHandler`** — a `DelegatingHandler` registered on the typed client. In Phase 2 it calls
`base.SendAsync` and nothing else. In Phase 3 it acquires a token via the on-behalf-of flow and
sets the `Authorization` header. The registration in `ServiceCollectionExtensions` does not change.

**`IUserPermissions`** — injected into views via `@inject`. `AllowAllUserPermissions` returns
`true` for everything and `"Guest"` as the display name. Views already read it:

```cshtml
@if (Permissions.CanPublish && Model.Status == Draft)
{
    <form asp-action="Publish" asp-route-id="@Model.Id" method="post">...</form>
}
```

Note the two conditions. Status gating is Phase 2's job and is real now. Permission gating is
Phase 3's job and is inert now. Keeping them as separate clauses from the start prevents the
Phase 3 change from having to disentangle them.

`_UserNav.cshtml` renders a "Not signed in" placeholder against the same interface, and becomes
the sign-in/sign-out control in Phase 3.

## Running both projects

Add a solution-level launch profile so `dotnet run` starts the API on `https://localhost:7001`
and the web app on `https://localhost:7002`, with `EventsApi:BaseUrl` in the web app's
`appsettings.Development.json` pointing at the former. Document the two-terminal fallback in the
README for anyone whose tooling ignores the profile.

## Risks

- **The API restarts and loses its seed data mid-demo.** Inherited from Phase 1's InMemory choice.
  Note it in the README next to the existing warning.
- **Playwright adds a browser download to first-run setup**, which cuts against Article IX's
  zero-dependency promise. Keep the UI tests in a separate project that is excluded from the
  default `dotnet test` run, and document the opt-in command.
- **Sharing `Contracts` couples client and server versioning.** Correct for a single-repo sample,
  wrong for independently deployed services. Say so in the README so nobody generalises it.

## Phase gate

Phase 2 is done when both projects run together, all twelve acceptance scenarios pass as
Playwright tests, the architecture tests confirm `Web` references no server assembly, and the
solution still contains zero Entra ID packages and zero `[Authorize]` attributes.
