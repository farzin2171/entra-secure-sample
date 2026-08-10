using EntraSample.Events.Client;
using EntraSample.Events.Contracts;

namespace EntraSample.Events.Web.Models;

/// <summary>
/// Web layer: the two directions of FR-105. <see cref="Parse"/> turns raw query-string input
/// into a normalised <see cref="CatalogueQuery"/> — invalid status becomes null (all statuses),
/// never an error page; a page below 1 becomes 1 (data-model.md §3). <see cref="ToRouteValues"/>
/// re-emits the query into pager and filter links, omitting defaults so addresses stay clean.
/// The pair is round-trip lossless: parse(emit(q)) == q, unit-tested per FR-105.
/// </summary>
public static class CatalogueQueryParser
{
    /// <summary>The API's default page size; never emitted into addresses (research R11).</summary>
    public const int DefaultPageSize = 20;

    /// <summary>Normalises raw query-string values into a catalogue query.</summary>
    /// <param name="status">The status filter as typed in the address; unrecognised → all statuses.</param>
    /// <param name="search">The search term; whitespace-only → none.</param>
    /// <param name="page">The 1-based page; missing or below 1 → 1.</param>
    /// <param name="pageSize">The page size; missing or below 1 → the API default (API caps at 100).</param>
    public static CatalogueQuery Parse(string? status, string? search, int? page, int? pageSize)
    {
        return new CatalogueQuery
        {
            Status = ParseStatus(status),
            Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            Page = page is >= 1 ? page.Value : 1,
            PageSize = pageSize is >= 1 ? pageSize.Value : DefaultPageSize,
        };
    }

    /// <summary>
    /// Matches by name only — Enum.TryParse would also accept numeric strings like "42" as
    /// undefined enum values, which must normalise to "all statuses" instead.
    /// </summary>
    private static EventProgramStatusDto? ParseStatus(string? status)
    {
        foreach (var candidate in Enum.GetValues<EventProgramStatusDto>())
        {
            if (string.Equals(candidate.ToString(), status, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Emits the query as route values for links and redirects. Defaults are omitted so the
    /// address carries only what the coordinator chose; a non-default page size from a shared
    /// address is preserved (FR-105, research R11).
    /// </summary>
    /// <param name="query">The query to emit.</param>
    /// <param name="page">Overrides the page — how pager links point at their target page.</param>
    public static Dictionary<string, string?> ToRouteValues(CatalogueQuery query, int? page = null)
    {
        var values = new Dictionary<string, string?>();
        var effectivePage = page ?? query.Page;

        if (query.Status is { } status)
        {
            values["status"] = status.ToString().ToLowerInvariant();
        }

        if (query.Search is not null)
        {
            values["search"] = query.Search;
        }

        if (effectivePage != 1)
        {
            values["page"] = effectivePage.ToString();
        }

        if (query.PageSize != DefaultPageSize)
        {
            values["pageSize"] = query.PageSize.ToString();
        }

        return values;
    }
}
