using EntraSample.Events.Client;
using EntraSample.Events.Contracts;

namespace EntraSample.Events.Web.Models;

/// <summary>
/// Web layer: everything the catalogue page renders — one API page, its paging metadata, and
/// the query that produced it, so the filter form and every pager link can re-emit the
/// coordinator's current view (FR-101..FR-105).
/// </summary>
public sealed class EventProgramListViewModel
{
    /// <summary>Builds the view model from the API's page and the query that fetched it.</summary>
    /// <param name="page">The page the API returned.</param>
    /// <param name="query">The normalised query that produced it.</param>
    public EventProgramListViewModel(PagedResponse<EventProgramResponse> page, CatalogueQuery query)
    {
        Items = page.Items;
        Query = query;
        Page = page.Page;
        PageSize = page.PageSize;
        TotalCount = page.TotalCount;
        TotalPages = page.TotalPages;
    }

    /// <summary>The programs on this page, possibly empty.</summary>
    public IReadOnlyList<EventProgramResponse> Items { get; }

    /// <summary>The coordinator's current view, re-emitted into every link (FR-105).</summary>
    public CatalogueQuery Query { get; }

    /// <summary>The 1-based page number the API served.</summary>
    public int Page { get; }

    /// <summary>The page size the API applied.</summary>
    public int PageSize { get; }

    /// <summary>How many programs match in total.</summary>
    public int TotalCount { get; }

    /// <summary>How many pages exist at this page size.</summary>
    public int TotalPages { get; }

    /// <summary>
    /// Whether a filter or search is applied — distinguishes "no programs at all" (invite
    /// creating the first) from "your filter matched nothing" (offer to clear it): two
    /// different empty states per the spec's edge cases.
    /// </summary>
    public bool IsFiltered => Query.Status is not null || Query.Search is not null;
}
