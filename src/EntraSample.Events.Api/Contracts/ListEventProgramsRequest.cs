namespace EntraSample.Events.Api.Contracts;

/// <summary>
/// Api layer: the query parameters for browsing the catalogue (FR-005..FR-007). Status arrives
/// as text so an unrecognised value can be refused with a 400 that lists the valid values
/// instead of a bare binding failure; the controller parses it after validation.
/// </summary>
public sealed record ListEventProgramsRequest
{
    /// <summary>When set, only programs with exactly this status are returned (FR-006).</summary>
    public string? Status { get; init; }

    /// <summary>When set, a case-insensitive substring match on title or location (FR-007).</summary>
    public string? Search { get; init; }

    /// <summary>The 1-based page number. Pages beyond the last yield an empty list.</summary>
    public int Page { get; init; } = 1;

    /// <summary>How many programs per page (default 20, capped at 100).</summary>
    public int PageSize { get; init; } = 20;
}
