# Contract: `IEventProgramApiClient` — EntraSample.Events.Client

**Feature**: `002-events-web-client` | **Date**: 2026-08-10

The seam between the web application and the Event Programs API. The web app's only route to
data (constitution Article I addendum); the analogue of Phase 1's repository interfaces
(Article III). Consumes the Phase 1 HTTP contract
([../../001-events-api/contracts/event-programs-api.yaml](../../001-events-api/contracts/event-programs-api.yaml))
and the shared `EntraSample.Events.Contracts` DTOs.

## Interface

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

## Method ↔ endpoint mapping

| Method | HTTP call | Success | Other outcomes |
|---|---|---|---|
| `SearchAsync` | `GET /api/event-programs?status=&search=&page=&pageSize=` | 200 → `Success(page)` | 400 → `ValidationFailure`; else per table below |
| `GetByIdAsync` | `GET /api/event-programs/{id}` | 200 → `Success(program)` | 404 → `NotFound` |
| `CreateAsync` | `POST /api/event-programs` | 201 → `Success(created)` | 400 → `ValidationFailure` |
| `UpdateAsync` | `PUT /api/event-programs/{id}` | 204 → `Success` | 400 / 404 / 409 |
| `PublishAsync` | `POST /api/event-programs/{id}/publish` | 204 → `Success` | 404 / 409 |
| `CancelAsync` | `POST /api/event-programs/{id}/cancel` | 204 → `Success` | 404 / 409 |
| `DeleteAsync` | `DELETE /api/event-programs/{id}` | 204 → `Success` | 404 |

## Outcome classification (all methods)

| HTTP result | `ApiResult` state | Payload carried |
|---|---|---|
| 200 / 201 / 204 | `Success` | deserialized body where the method returns one |
| 400 with `ValidationProblemDetails` | `ValidationFailure` | `errors` dictionary, DTO-property-keyed |
| 404 | `NotFound` | — |
| 409 with `ProblemDetails` | `Conflict` | problem `detail` as `Message` |
| 403 | `Forbidden` | — (unreachable until Phase 3; classified now) |
| 5xx, network failure, timeout, malformed body | `Unavailable` | — (cause logged inside the client, never returned) |

## Guarantees

1. **No leakage**: no `HttpRequestException`, `HttpResponseMessage`, status code, or raw JSON
   crosses this interface. Callers see `ApiResult` states only (FR-116).
2. **No throwing for expected traffic**: 400/404/409 are return values, not exceptions.
   `Unavailable` is also a return value — the client catches transport exceptions itself.
3. **Cancellation**: every method honours its `CancellationToken` (request aborts propagate).
4. **Serialization**: `System.Text.Json` web defaults; status enum values `draft` /
   `published` / `cancelled` — byte-compatible with the Phase 1 wire format.
5. **Configuration**: base address from `EventsApi:BaseUrl` via `AddEventProgramApiClient(config)`;
   missing configuration fails at startup, not first request (FR-118).
6. **Resilience**: standard resilience handler (retry/circuit-breaker/timeout, total ~5s) sits
   in the pipeline; exhausted retries surface as `Unavailable` (research R5).
7. **Phase 3 seam**: `ApiTokenHandler` (`DelegatingHandler`) is registered in the pipeline and
   is a pass-through in this phase. Its registration — not the interface, not the callers —
   is where Phase 3 attaches token acquisition.

## Registration contract

```csharp
services.AddEventProgramApiClient(configuration);
// binds EventsApi:BaseUrl, adds ApiTokenHandler + standard resilience handler,
// registers IEventProgramApiClient → EventProgramApiClient (typed client)
```

## Verification

- Unit tests drive every row of the outcome table through a stubbed `HttpMessageHandler`.
- An architecture test asserts `EntraSample.Events.Web` types never reference
  `System.Net.Http.HttpResponseMessage` / raw `HttpClient` — controllers depend on this
  interface only (Article IV analogue).
