namespace EntraSample.Events.Client;

/// <summary>
/// Client layer: a closed, discriminated outcome for an API call (research R6). Exactly one of
/// the six state flags is true; controllers switch exhaustively instead of catching exceptions,
/// because the API's failure modes — validation, not-found, conflict — are expected traffic
/// (FR-112, FR-113). No status code, response message, or raw body is carried here (FR-116).
/// </summary>
public class ApiResult
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors =
        new Dictionary<string, string[]>();

    /// <summary>Creates a result in the given state. Use the static factories instead.</summary>
    private protected ApiResult(
        ApiOutcome outcome,
        IReadOnlyDictionary<string, string[]>? errors,
        string? message)
    {
        Outcome = outcome;
        Errors = errors ?? NoErrors;
        Message = message;
    }

    /// <summary>Which of the six outcomes this result is; exactly one flag below matches.</summary>
    private protected ApiOutcome Outcome { get; }

    /// <summary>The call succeeded (HTTP 200 / 201 / 204).</summary>
    public bool IsSuccess => Outcome == ApiOutcome.Success;

    /// <summary>The API refused the input (HTTP 400); <see cref="Errors"/> names each field.</summary>
    public bool IsValidationFailure => Outcome == ApiOutcome.ValidationFailure;

    /// <summary>The resource does not exist (HTTP 404).</summary>
    public bool IsNotFound => Outcome == ApiOutcome.NotFound;

    /// <summary>The action is not legal for the resource's current state (HTTP 409); <see cref="Message"/> says why.</summary>
    public bool IsConflict => Outcome == ApiOutcome.Conflict;

    /// <summary>The caller may not perform the action (HTTP 403). Unreachable until Phase 3; classified now.</summary>
    public bool IsForbidden => Outcome == ApiOutcome.Forbidden;

    /// <summary>The API could not be reached or answered unusably (network failure, timeout, 5xx, malformed body).</summary>
    public bool IsUnavailable => Outcome == ApiOutcome.Unavailable;

    /// <summary>
    /// Validation messages keyed by DTO property name, empty unless <see cref="IsValidationFailure"/>.
    /// Keys map into <c>ModelState</c> by the web layer (FR-112), so they must match form
    /// view-model property names.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    /// <summary>
    /// The human-readable conflict explanation (the problem `detail`), null unless
    /// <see cref="IsConflict"/>. Feeds FR-113's plain-language rejection message.
    /// </summary>
    public string? Message { get; }

    /// <summary>The call succeeded.</summary>
    public static ApiResult Success() => new(ApiOutcome.Success, null, null);

    /// <summary>The API refused the input, naming each failing field.</summary>
    /// <param name="errors">Field-keyed validation messages from the API's 400 response.</param>
    public static ApiResult ValidationFailure(IReadOnlyDictionary<string, string[]> errors) =>
        new(ApiOutcome.ValidationFailure, errors, null);

    /// <summary>The resource does not exist.</summary>
    public static ApiResult NotFound() => new(ApiOutcome.NotFound, null, null);

    /// <summary>The action is not legal for the resource's current state.</summary>
    /// <param name="message">The API's human-readable explanation.</param>
    public static ApiResult Conflict(string message) => new(ApiOutcome.Conflict, null, message);

    /// <summary>The caller may not perform the action.</summary>
    public static ApiResult Forbidden() => new(ApiOutcome.Forbidden, null, null);

    /// <summary>The API could not be reached or answered unusably.</summary>
    public static ApiResult Unavailable() => new(ApiOutcome.Unavailable, null, null);

    /// <summary>The closed set of outcomes an API call can have (data-model.md §2).</summary>
    private protected enum ApiOutcome
    {
        /// <summary>HTTP 200 / 201 / 204.</summary>
        Success,

        /// <summary>HTTP 400 with a field-keyed errors dictionary.</summary>
        ValidationFailure,

        /// <summary>HTTP 404.</summary>
        NotFound,

        /// <summary>HTTP 409 with a human-readable detail.</summary>
        Conflict,

        /// <summary>HTTP 403 (Phase 3).</summary>
        Forbidden,

        /// <summary>Transport failure, timeout, 5xx, or malformed body.</summary>
        Unavailable,
    }
}

/// <summary>
/// Client layer: an <see cref="ApiResult"/> that carries a payload on success. <see cref="Value"/>
/// is non-null exactly when <see cref="ApiResult.IsSuccess"/> is true.
/// </summary>
/// <typeparam name="T">The payload type returned by the API on success.</typeparam>
public sealed class ApiResult<T> : ApiResult
    where T : class
{
    private ApiResult(
        ApiOutcome outcome,
        T? value,
        IReadOnlyDictionary<string, string[]>? errors,
        string? message)
        : base(outcome, errors, message)
    {
        Value = value;
    }

    /// <summary>The deserialized payload, non-null exactly when <see cref="ApiResult.IsSuccess"/>.</summary>
    public T? Value { get; }

    /// <summary>The call succeeded with the given payload.</summary>
    /// <param name="value">The deserialized response body.</param>
    public static ApiResult<T> Success(T value) => new(ApiOutcome.Success, value, null, null);

    /// <summary>The API refused the input, naming each failing field.</summary>
    /// <param name="errors">Field-keyed validation messages from the API's 400 response.</param>
    public static new ApiResult<T> ValidationFailure(IReadOnlyDictionary<string, string[]> errors) =>
        new(ApiOutcome.ValidationFailure, null, errors, null);

    /// <summary>The resource does not exist.</summary>
    public static new ApiResult<T> NotFound() => new(ApiOutcome.NotFound, null, null, null);

    /// <summary>The action is not legal for the resource's current state.</summary>
    /// <param name="message">The API's human-readable explanation.</param>
    public static new ApiResult<T> Conflict(string message) =>
        new(ApiOutcome.Conflict, null, null, message);

    /// <summary>The caller may not perform the action.</summary>
    public static new ApiResult<T> Forbidden() => new(ApiOutcome.Forbidden, null, null, null);

    /// <summary>The API could not be reached or answered unusably.</summary>
    public static new ApiResult<T> Unavailable() => new(ApiOutcome.Unavailable, null, null, null);
}
