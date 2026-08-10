using EntraSample.Events.Contracts;

namespace EntraSample.Events.Client;

/// <summary>
/// Client layer: the coordinator's current view of the catalogue — filter, search term, page,
/// and page size (spec Key Entity "Catalogue Query"). Lives in the Client assembly because
/// <see cref="IEventProgramApiClient.SearchAsync"/> accepts it and Client cannot see the web
/// project; the web layer binds it from the query string and re-emits it into every pager and
/// filter link so the address bar is the single source of truth (FR-105). Maps 1:1 onto the
/// API's list query (data-model.md §3).
/// </summary>
public sealed record CatalogueQuery
{
    /// <summary>When set, only programs with exactly this status (FR-103); null means all.</summary>
    public EventProgramStatusDto? Status { get; init; }

    /// <summary>When set, a case-insensitive substring match on title or location (FR-104).</summary>
    public string? Search { get; init; }

    /// <summary>The 1-based page number (FR-102). Defaults to the first page.</summary>
    public int Page { get; init; } = 1;

    /// <summary>
    /// Programs per page. Fixed at the API's default of 20 — no UI control offers it, but a
    /// value arriving in a shared address is honoured (clarification 2026-08-10; research R11).
    /// </summary>
    public int PageSize { get; init; } = 20;
}
