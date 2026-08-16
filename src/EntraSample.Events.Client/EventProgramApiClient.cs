using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EntraSample.Events.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Identity.Client;

namespace EntraSample.Events.Client;

/// <summary>
/// Client layer: the one implementation of <see cref="IEventProgramApiClient"/> — a typed
/// <see cref="HttpClient"/> that translates every HTTP outcome into a discriminated
/// <see cref="ApiResult"/> (research R6). Transport failures, timeouts, 5xx responses, and
/// malformed bodies are caught, logged, and returned as <c>Unavailable</c>; no
/// <see cref="HttpRequestException"/>, status code, or raw payload ever escapes (FR-116).
/// Caller-initiated cancellation and <see cref="MsalUiRequiredException"/> (raised by
/// <c>ApiTokenHandler</c> when re-authentication or consent is needed) both propagate instead —
/// the latter must reach <c>AuthorizeForScopesAttribute</c> on the Web controller so it can
/// re-challenge the user, rather than being reported as a generic <c>Unavailable</c> (FR-009,
/// FR-016).
/// </summary>
public sealed class EventProgramApiClient : IEventProgramApiClient
{
    private const string BasePath = "api/event-programs";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly ILogger<EventProgramApiClient> _logger;

    /// <summary>Creates the client over the factory-managed <see cref="HttpClient"/>.</summary>
    /// <param name="http">The typed client; base address and handler pipeline are configured in <c>AddEventProgramApiClient</c>.</param>
    /// <param name="logger">Sink for the transport detail that is never shown to the coordinator (FR-116).</param>
    public EventProgramApiClient(HttpClient http, ILogger<EventProgramApiClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task<ApiResult<PagedResponse<EventProgramResponse>>> SearchAsync(
        CatalogueQuery query,
        CancellationToken cancellationToken)
    {
        return SendForPayloadAsync<PagedResponse<EventProgramResponse>>(
            () => new HttpRequestMessage(HttpMethod.Get, BuildSearchUri(query)),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResult<EventProgramResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return SendForPayloadAsync<EventProgramResponse>(
            () => new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/{id}"),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResult<EventProgramResponse>> CreateAsync(
        CreateEventProgramRequest request,
        CancellationToken cancellationToken)
    {
        return SendForPayloadAsync<EventProgramResponse>(
            () => new HttpRequestMessage(HttpMethod.Post, BasePath)
            {
                Content = JsonContent.Create(request, options: Json),
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResult> UpdateAsync(
        Guid id,
        UpdateEventProgramRequest request,
        CancellationToken cancellationToken)
    {
        return SendAsync(
            () => new HttpRequestMessage(HttpMethod.Put, $"{BasePath}/{id}")
            {
                Content = JsonContent.Create(request, options: Json),
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResult> PublishAsync(Guid id, CancellationToken cancellationToken)
    {
        return SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/{id}/publish"),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResult> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        return SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/{id}/cancel"),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        return SendAsync(
            () => new HttpRequestMessage(HttpMethod.Delete, $"{BasePath}/{id}"),
            cancellationToken);
    }

    private static string BuildSearchUri(CatalogueQuery query)
    {
        var parameters = new List<string>
        {
            $"page={query.Page}",
            $"pageSize={query.PageSize}",
        };

        if (query.Status is { } status)
        {
            parameters.Add($"status={status.ToString().ToLowerInvariant()}");
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            parameters.Add($"search={Uri.EscapeDataString(query.Search)}");
        }

        return $"{BasePath}?{string.Join("&", parameters)}";
    }

    /// <summary>Sends a request whose success carries no body (204 family).</summary>
    private async Task<ApiResult> SendAsync(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            using var request = requestFactory();
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (MsalUiRequiredException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Event Programs API request failed at the transport layer.");
            return ApiResult.Unavailable();
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success();
            }

            return await ClassifyFailureAsync(
                response,
                ApiResult.ValidationFailure,
                ApiResult.NotFound,
                ApiResult.Conflict,
                ApiResult.Forbidden,
                ApiResult.Unavailable,
                cancellationToken);
        }
    }

    /// <summary>Sends a request whose success carries a JSON payload (200/201).</summary>
    private async Task<ApiResult<T>> SendForPayloadAsync<T>(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
        where T : class
    {
        HttpResponseMessage response;
        try
        {
            using var request = requestFactory();
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (MsalUiRequiredException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Event Programs API request failed at the transport layer.");
            return ApiResult<T>.Unavailable();
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    var payload = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
                    if (payload is null)
                    {
                        _logger.LogWarning(
                            "Event Programs API returned {StatusCode} with an empty body where {Payload} was expected.",
                            (int)response.StatusCode,
                            typeof(T).Name);
                        return ApiResult<T>.Unavailable();
                    }

                    return ApiResult<T>.Success(payload);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (JsonException exception)
                {
                    _logger.LogWarning(
                        exception,
                        "Event Programs API returned {StatusCode} with a body that could not be read as {Payload}.",
                        (int)response.StatusCode,
                        typeof(T).Name);
                    return ApiResult<T>.Unavailable();
                }
            }

            return await ClassifyFailureAsync(
                response,
                ApiResult<T>.ValidationFailure,
                ApiResult<T>.NotFound,
                ApiResult<T>.Conflict,
                ApiResult<T>.Forbidden,
                ApiResult<T>.Unavailable,
                cancellationToken);
        }
    }

    /// <summary>
    /// Maps a non-success status onto the closed outcome set (contract: outcome classification
    /// table). Shared by the payload and no-payload paths via the caller's factory methods.
    /// </summary>
    private async Task<TResult> ClassifyFailureAsync<TResult>(
        HttpResponseMessage response,
        Func<IReadOnlyDictionary<string, string[]>, TResult> validationFailure,
        Func<TResult> notFound,
        Func<string, TResult> conflict,
        Func<TResult> forbidden,
        Func<TResult> unavailable,
        CancellationToken cancellationToken)
    {
        switch (response.StatusCode)
        {
            case HttpStatusCode.BadRequest:
            {
                var problem = await ReadProblemAsync(response, cancellationToken);
                if (problem?.Errors is null)
                {
                    _logger.LogWarning("Event Programs API returned 400 without a readable errors dictionary.");
                    return unavailable();
                }

                return validationFailure(problem.Errors);
            }

            case HttpStatusCode.NotFound:
                return notFound();

            case HttpStatusCode.Conflict:
            {
                var problem = await ReadProblemAsync(response, cancellationToken);
                return conflict(
                    problem?.Detail ?? "The action is not possible for the program's current status.");
            }

            case HttpStatusCode.Forbidden:
                return forbidden();

            default:
                _logger.LogWarning(
                    "Event Programs API returned unexpected status {StatusCode}.",
                    (int)response.StatusCode);
                return unavailable();
        }
    }

    private async Task<ProblemDocument?> ReadProblemAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemDocument>(Json, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Event Programs API problem response body could not be parsed.");
            return null;
        }
    }

    /// <summary>
    /// The slice of an RFC 7807 problem document the client reads — parsed here so no ASP.NET
    /// Core ProblemDetails type is needed and nothing rawer than these two fields travels on.
    /// </summary>
    private sealed record ProblemDocument(string? Detail, Dictionary<string, string[]>? Errors);
}
